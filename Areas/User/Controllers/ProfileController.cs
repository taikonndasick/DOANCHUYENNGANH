using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;
using System.Text.RegularExpressions;

namespace QuanLyKTX.Areas.User.Controllers
{
    [Area("User")]
    [Authorize(Roles = "User")]
    public class ProfileController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IWebHostEnvironment _environment;
        private static readonly string[] AllowedPortraitExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
        private const long MaxPortraitUploadSize = 5 * 1024 * 1024;

        public ProfileController(
            ApplicationDbContext context,
            UserManager<IdentityUser> userManager,
            IWebHostEnvironment environment)
        {
            _context = context;
            _userManager = userManager;
            _environment = environment;
        }

        public async Task<IActionResult> Index()
        {
            var resident = await GetCurrentResidentAsync(includeResidence: false);
            ViewBag.PortraitPhotoPath = await GetPortraitPhotoPathAsync(resident);
            return View(resident);
        }

        public async Task<IActionResult> Residence()
        {
            var resident = await GetCurrentResidentAsync(includeResidence: true);

            var gender = resident?.Gender;
            var availableRooms = await Services.BedAllocation.RoomsForAdmission(_context)
                .Include(x => x.Building)
                .Where(x => x.Status != "Bảo trì" && x.Status != "Ngưng sử dụng" && x.CurrentOccupancy < x.MaxOccupancy)
                .Where(x => gender != null && x.Building != null && x.Building.AllowedGender == gender)
                .OrderBy(x => x.Building != null ? x.Building.Name : "")
                .ThenBy(x => x.ApartmentCode)
                .ToListAsync();

            var pendingRoomRequest = false;
            if (resident != null)
            {
                pendingRoomRequest = await _context.StudentRequestForms.AnyAsync(x =>
                    x.ResidentProfileId == resident.Id &&
                    x.FormType == "Đăng ký phòng" &&
                    (x.Status == "Chờ duyệt" || x.Status == "Danh sách chờ"));
            }

            if (resident != null)
            {
                var queued = await _context.StudentRequestForms.Where(x => x.ResidentProfileId == resident.Id &&
                    x.FormType == "Đăng ký phòng" && x.Status == "Danh sách chờ")
                    .OrderBy(x => x.Id).FirstOrDefaultAsync();
                if (queued != null)
                {
                    ViewBag.QueuePosition = 1 + await _context.StudentRequestForms.CountAsync(x =>
                        x.FormType == "Đăng ký phòng" && x.Status == "Danh sách chờ" &&
                        x.RequestedRoomCapacity == queued.RequestedRoomCapacity &&
                        x.ResidentProfile!.Gender == resident.Gender &&
                        (x.CreatedAt < queued.CreatedAt || (x.CreatedAt == queued.CreatedAt && x.Id < queued.Id)));
                }
            }

            ViewBag.AvailableRooms = availableRooms;
            ViewBag.PendingRoomRequest = pendingRoomRequest;
            var now = DateTime.Now;
            ViewBag.RegistrationPeriods = await _context.RegistrationPeriods.Where(x =>
                x.Purpose == "Residence" && x.OpensAt <= now && x.ClosesAt >= now).OrderBy(x => x.ResidenceStart).ToListAsync();
            if (resident != null)
                ViewBag.Contracts = await _context.ResidenceContracts.AsNoTracking()
                    .Where(x => x.ResidentProfileId == resident.Id).OrderByDescending(x => x.Id).ToListAsync();

            return View(resident);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RegisterRoom(int apartmentId, int startDateOption, string? note)
        {
            var resident = await GetCurrentResidentAsync(includeResidence: false);
            if (resident == null)
            {
                TempData["Error"] = "Tài khoản chưa được gắn với hồ sơ sinh viên nên chưa thể đăng ký phòng.";
                return RedirectToAction(nameof(Residence));
            }

            if (resident.ApartmentId.HasValue && (resident.Status == "Đang ở" || resident.Status == "Chờ thanh toán" || resident.Status == "Chờ ký" || resident.Status == "Active"))
            {
                TempData["Error"] = "Sinh viên đã có phòng hoặc đang chờ thanh toán nhận phòng nên không thể gửi thêm yêu cầu đăng ký phòng mới.";
                return RedirectToAction(nameof(Residence));
            }

            var hasPending = await _context.StudentRequestForms.AnyAsync(x =>
                x.ResidentProfileId == resident.Id &&
                x.FormType == "Đăng ký phòng" &&
                (x.Status == "Chờ duyệt" || x.Status == "Danh sách chờ"));

            if (hasPending)
            {
                TempData["Error"] = "Bạn đang có một yêu cầu đăng ký phòng chờ duyệt. Vui lòng chờ admin xử lý trước khi gửi yêu cầu mới.";
                return RedirectToAction(nameof(Residence));
            }

            var now = DateTime.Now;
            var period = await _context.RegistrationPeriods.SingleOrDefaultAsync(x => x.Id == startDateOption &&
                x.Purpose == "Residence" && x.OpensAt <= now && x.ClosesAt >= now);
            if (period == null)
            {
                TempData["Error"] = "Đợt đăng ký không tồn tại hoặc không mở nhận đơn.";
                return RedirectToAction(nameof(Residence));
            }

            var startDate = period.ResidenceStart.ToDateTime(TimeOnly.MinValue);
            var endDate = period.ResidenceEnd.ToDateTime(TimeOnly.MinValue);
            var numberOfMonths = CalculateMonthCount(startDate, endDate);

            var room = await _context.Apartments
                .Include(x => x.Building)
                .FirstOrDefaultAsync(x => x.Id == apartmentId);

            if (room == null)
            {
                TempData["Error"] = "Phòng bạn chọn không tồn tại.";
                return RedirectToAction(nameof(Residence));
            }

            if (room.Status == "Bảo trì" || room.Status == "Ngưng sử dụng" || room.CurrentOccupancy >= room.MaxOccupancy)
            {
                TempData["Error"] = "Phòng này hiện không còn khả dụng. Vui lòng chọn phòng khác.";
                return RedirectToAction(nameof(Residence));
            }

            if (room.Building?.AllowedGender == null || room.Building.AllowedGender != resident.Gender)
            {
                TempData["Error"] = "Tòa nhà chưa được cấu hình hoặc không phù hợp với giới tính trong hồ sơ.";
                return RedirectToAction(nameof(Residence));
            }

            var totalAmount = room.RoomPrice;

            var content =
                $"MaPhong: {room.Id}\n" +
                $"NgayBatDau: {startDate:yyyy-MM-dd}\n" +
                $"NgayKetThuc: {endDate:yyyy-MM-dd}\n" +
                $"SoThang: {numberOfMonths}\n" +
                $"DonGiaThang: {room.RoomPrice}\n" +
                $"TongTienDuKien: {totalAmount}\n" +
                $"Tòa nhà: {room.Building?.Name ?? "-"}\n" +
                $"Phòng: {room.ApartmentCode}\n" +
                $"Loại phòng: {room.ApartmentType}\n" +
                $"Số lượng hiện tại: {room.CurrentOccupancy}/{room.MaxOccupancy}\n" +
                $"Ngày bắt đầu dự kiến: {startDate:dd/MM/yyyy}\n" +
                $"Ngày kết thúc dự kiến: {endDate:dd/MM/yyyy}\n" +
                $"Đơn giá phòng: {room.RoomPrice:N0} đ/tháng\n" +
                $"Số tháng đăng ký: {numberOfMonths}\n" +
                $"Tiền phòng tháng đầu dự kiến: {totalAmount:N0} đ; các tháng tiếp theo phát hành riêng.\n" +
                $"Ghi chú: {(string.IsNullOrWhiteSpace(note) ? "Không có" : note.Trim())}";

            _context.StudentRequestForms.Add(new StudentRequestForm
            {
                ResidentProfileId = resident.Id,
                FormType = "Đăng ký phòng",
                RegistrationPeriodId = period.Id,
                Title = $"Đăng ký phòng {room.ApartmentCode}",
                Content = content,
                Status = "Chờ duyệt",
                CreatedAt = DateTime.Now
            });

            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã gửi yêu cầu đăng ký phòng. Sau khi admin duyệt, hệ thống sẽ tạo hóa đơn nhận phòng ở trạng thái chờ thanh toán.";
            return RedirectToAction(nameof(Residence));
        }

        [HttpGet]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> JoinWaitlist(int periodId, int capacity)
        {
            var resident = await GetCurrentResidentAsync(includeResidence: false);
            if (resident == null) return Challenge();
            var now = DateTime.Now;
            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
                var period = await _context.RegistrationPeriods.FindAsync(periodId);
                if (resident.ApartmentId != null || resident.Gender is not ("Nam" or "Nữ") ||
                    capacity is not (2 or 4 or 6 or 8) || period?.Purpose != "Residence" ||
                    period.OpensAt > now || period.ClosesAt < now ||
                    await _context.StudentRequestForms.AnyAsync(x => x.ResidentProfileId == resident.Id &&
                        x.FormType == "Đăng ký phòng" && (x.Status == "Chờ duyệt" || x.Status == "Danh sách chờ")))
                {
                    TempData["Error"] = "Không đủ điều kiện vào hàng chờ hoặc bạn đã có đơn đang xử lý.";
                    return RedirectToAction(nameof(Residence));
                }

                if (await _context.Apartments.AnyAsync(x => x.RoomTypeCapacity == capacity &&
                    x.Building!.AllowedGender == resident.Gender && x.CurrentOccupancy < x.MaxOccupancy &&
                    x.Status != "Bảo trì" && x.Status != "Ngưng sử dụng"))
                {
                    TempData["Error"] = "Loại phòng này còn chỗ. Vui lòng đăng ký phòng trực tiếp.";
                    return RedirectToAction(nameof(Residence));
                }

                _context.StudentRequestForms.Add(new StudentRequestForm
                {
                    ResidentProfileId = resident.Id, RegistrationPeriodId = period.Id, RequestedRoomCapacity = capacity,
                    FormType = "Đăng ký phòng", Title = $"Chờ phòng {capacity} người", Status = "Danh sách chờ",
                    Content = $"NgayBatDau: {period.ResidenceStart:yyyy-MM-dd}\nNgayKetThuc: {period.ResidenceEnd:yyyy-MM-dd}"
                });

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                TempData["Success"] = "Đã ghi nhận vào danh sách chờ.";
            }
            catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
            {
                TempData["Error"] = "Danh sách chờ vừa thay đổi. Vui lòng kiểm tra và gửi lại.";
            }

            return RedirectToAction(nameof(Residence));
        }

        [HttpGet]
        public async Task<IActionResult> Transfer()
        {
            var resident = await GetCurrentResidentAsync(includeResidence: true);
            if (resident?.Apartment == null) return RedirectToAction(nameof(Residence));

            var room = resident.Apartment;
            var rooms = await Services.BedAllocation.RoomsForAdmission(_context).AsNoTracking().Include(x => x.Building)
                .Where(x => x.Id != room.Id && x.ApartmentType == room.ApartmentType && x.RoomPrice == room.RoomPrice &&
                    x.Building != null && x.Building.AllowedGender != null && x.Building.AllowedGender == resident.Gender &&
                    x.CurrentOccupancy < x.MaxOccupancy && x.Status != "Bảo trì" && x.Status != "Ngưng sử dụng")
                .OrderBy(x => x.ApartmentCode).ToListAsync();
            var roomIds = rooms.Select(x => x.Id).ToArray();
            ViewBag.AvailableBeds = await Services.BedAllocation.AvailableBeds(_context).Include(x => x.Phong)
                .Where(x => roomIds.Contains(x.MaPhong)).ToListAsync();
            return View(rooms);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Transfer(int apartmentId, string? reason, int? maGiuong)
        {
            var resident = await GetCurrentResidentAsync(includeResidence: true);
            if (resident?.Apartment == null) return RedirectToAction(nameof(Residence));

            var minimumEnd = DateOnly.FromDateTime(DateTime.Today.AddDays(30));
            var canTransfer = await _context.ResidenceContracts.AnyAsync(x => x.ResidentProfileId == resident.Id &&
                x.ApartmentId == resident.ApartmentId && x.Status == "Active" && x.EndDate >= minimumEnd);
            var unpaid = await _context.Invoices.AnyAsync(x => x.ResidentProfileId == resident.Id && x.Status == "Unpaid");
            var pending = await _context.StudentRequestForms.AnyAsync(x => x.ResidentProfileId == resident.Id &&
                x.FormType == "Chuyển phòng" && x.Status == "Chờ duyệt");
            var target = await _context.Apartments.Include(x => x.Building).SingleOrDefaultAsync(x => x.Id == apartmentId);
            if (!await Services.BedAllocation.AvailableBeds(_context).AnyAsync(x => x.MaGiuong == maGiuong && x.MaPhong == apartmentId))
            {
                TempData["Error"] = "Chọn giường trống thuộc đúng phòng đích.";
                return RedirectToAction(nameof(Transfer));
            }
            if (!canTransfer || unpaid || pending || reason?.Trim().Length is not >= 10 ||
                target == null || target.Id == resident.ApartmentId || target.ApartmentType != resident.Apartment.ApartmentType ||
                target.RoomPrice != resident.Apartment.RoomPrice || target.Building?.AllowedGender == null ||
                target.Building.AllowedGender != resident.Gender || target.CurrentOccupancy >= target.MaxOccupancy ||
                target.Status is "Bảo trì" or "Ngưng sử dụng")
            {
                TempData["Error"] = "Cần hợp đồng còn ít nhất 30 ngày, không có hóa đơn chưa thanh toán hoặc đơn đang chờ, phòng phù hợp còn chỗ và lý do ít nhất 10 ký tự.";
                return RedirectToAction(nameof(Transfer));
            }

            _context.StudentRequestForms.Add(new StudentRequestForm
            {
                ResidentProfileId = resident.Id,
                FormType = "Chuyển phòng",
                MaGiuongDich = maGiuong,
                Title = $"Xin chuyển phòng sang {target.ApartmentCode}",
                Content = $"MaPhongDich: {target.Id}\nPhòng đích: {target.ApartmentCode}\nLý do: {reason!.Trim()}"
            });
            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã gửi đơn chuyển phòng.";
            return RedirectToAction("Submitted", "Form");
        }

        [HttpGet]
        public async Task<IActionResult> Renew()
        {
            var now = DateTime.Now;
            return View(await _context.RegistrationPeriods.Where(x =>
                x.Purpose == "Renewal" && x.OpensAt <= now && x.ClosesAt >= now)
                .OrderBy(x => x.ResidenceStart).ToListAsync());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Renew(int periodId)
        {
            var resident = await GetCurrentResidentAsync(includeResidence: false);
            if (resident == null) return Challenge();

            var today = DateOnly.FromDateTime(DateTime.Today);
            var now = DateTime.Now;
            var period = await _context.RegistrationPeriods.SingleOrDefaultAsync(x => x.Id == periodId &&
                x.Purpose == "Renewal" && x.OpensAt <= now && x.ClosesAt >= now);
            var contract = await _context.ResidenceContracts.SingleOrDefaultAsync(x => x.ResidentProfileId == resident.Id &&
                x.Status == "Active" && x.EndDate >= today);

            if (period == null || contract == null || period.ResidenceEnd <= contract.EndDate ||
                period.ResidenceStart > contract.EndDate.AddDays(1) ||
                await _context.Invoices.AnyAsync(x => x.ResidentProfileId == resident.Id && x.Status == "Unpaid" && x.DueDate < now))
            {
                TempData["Error"] = "Cần đợt gia hạn đang mở, hợp đồng còn hạn và không còn khoản cá nhân quá hạn.";
                return RedirectToAction(nameof(Renew));
            }

            _context.StudentRequestForms.Add(new StudentRequestForm
            {
                ResidentProfileId = resident.Id, RegistrationPeriodId = period.Id, RenewalContractId = contract.Id,
                FormType = "Gia hạn", Title = $"Gia hạn {period.Name}", Content = $"Hợp đồng {contract.ContractNumber} đến {period.ResidenceEnd:dd/MM/yyyy}"
            });
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
            {
                TempData["Error"] = "Bạn đã gửi đơn cho đợt gia hạn này.";
                return RedirectToAction(nameof(Renew));
            }
            TempData["Success"] = "Đã gửi đơn gia hạn.";
            return RedirectToAction("Submitted", "Form");
        }

        public async Task<IActionResult> PrintContract(int id)
        {
            var resident = await GetCurrentResidentAsync(includeResidence: false);
            if (resident == null) return Challenge();
            var contract = await _context.ResidenceContracts.Include(x => x.Giuong).Include(x => x.ResidentProfile).Include(x => x.Apartment)
                .SingleOrDefaultAsync(x => x.Id == id && x.ResidentProfileId == resident.Id);
            return contract == null ? NotFound() : View("~/Views/Shared/ResidenceContractPrint.cshtml", contract);
        }
        public async Task<IActionResult> Settings()
        {
            var resident = await GetCurrentResidentAsync(includeResidence: false);
            return View(resident);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Settings(string? phoneNumber, string? email, string? address)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Auth", new { area = "" });

            var resident = await _context.ResidentProfiles.FirstOrDefaultAsync(x => x.UserId == user.Id);
            if (resident == null)
            {
                TempData["Error"] = "Tài khoản chưa được gắn với hồ sơ sinh viên. Vui lòng chờ admin duyệt hồ sơ.";
                return RedirectToAction(nameof(Settings));
            }

            phoneNumber = phoneNumber?.Trim();
            email = email?.Trim();
            address = address?.Trim();

            if (string.IsNullOrWhiteSpace(phoneNumber) || !Regex.IsMatch(phoneNumber, @"\A0[0-9]{9}\z"))
            {
                TempData["Error"] = "Số điện thoại phải gồm đúng 10 chữ số và bắt đầu bằng số 0.";
                return RedirectToAction(nameof(Settings));
            }

            resident.PhoneNumber = phoneNumber;
            resident.Email = email;
            resident.Address = address;
            user.PhoneNumber = phoneNumber;
            user.Email = email;

            await _context.SaveChangesAsync();
            await _userManager.UpdateAsync(user);
            TempData["Success"] = "Đã cập nhật thông tin liên hệ.";
            return RedirectToAction(nameof(Settings));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdatePortraitPhoto(IFormFile? portraitPhoto)
        {
            var resident = await GetCurrentResidentAsync(includeResidence: false);
            if (resident == null)
            {
                TempData["Error"] = "Tài khoản chưa có hồ sơ sinh viên để cập nhật ảnh thẻ.";
                return RedirectToAction(nameof(Index));
            }

            if (portraitPhoto == null || portraitPhoto.Length == 0)
            {
                TempData["Error"] = "Vui lòng chọn ảnh thẻ mới trước khi lưu.";
                return RedirectToAction(nameof(Index));
            }

            if (portraitPhoto.Length > MaxPortraitUploadSize)
            {
                TempData["Error"] = "Dung lượng ảnh thẻ không được vượt quá 5MB.";
                return RedirectToAction(nameof(Index));
            }

            var extension = Path.GetExtension(portraitPhoto.FileName).ToLowerInvariant();
            if (!AllowedPortraitExtensions.Contains(extension))
            {
                TempData["Error"] = "Chỉ hỗ trợ ảnh JPG, PNG hoặc WEBP.";
                return RedirectToAction(nameof(Index));
            }

            var registration = await FindCurrentRegistrationAsync(resident);
            if (registration == null)
            {
                TempData["Error"] = "Không tìm thấy hồ sơ đăng ký gốc để cập nhật ảnh thẻ.";
                return RedirectToAction(nameof(Index));
            }

            var filePath = await SavePortraitPhotoAsync(portraitPhoto, registration.Id);
            var portraitDocument = registration.Documents
                .FirstOrDefault(x => x.DocumentType == "PortraitPhoto");

            if (portraitDocument == null)
            {
                registration.Documents.Add(new StudentRegistrationDocument
                {
                    StudentRegistrationId = registration.Id,
                    DocumentType = "PortraitPhoto",
                    FilePath = filePath,
                    OriginalFileName = portraitPhoto.FileName,
                    UploadedAt = DateTime.Now
                });
            }
            else
            {
                portraitDocument.FilePath = filePath;
                portraitDocument.OriginalFileName = portraitPhoto.FileName;
                portraitDocument.UploadedAt = DateTime.Now;
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã cập nhật ảnh thẻ sinh viên.";
            return RedirectToAction(nameof(Index));
        }

        private async Task<ResidentProfile?> GetCurrentResidentAsync(bool includeResidence)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(userId)) return null;

            var query = _context.ResidentProfiles.AsQueryable();

            if (includeResidence)
            {
                query = query
                    .Include(x => x.Apartment)
                        .ThenInclude(a => a!.Building)
                    .Include(x => x.Apartment)
                        .ThenInclude(a => a!.Residents);
            }
            else
            {
                query = query.Include(x => x.Apartment);
            }

            return await query.FirstOrDefaultAsync(x => x.UserId == userId);
        }

        private async Task<string?> GetPortraitPhotoPathAsync(ResidentProfile? resident)
        {
            var registration = await FindCurrentRegistrationAsync(resident);

            return registration?.Documents.FirstOrDefault(x => x.DocumentType == "PortraitPhoto")?.FilePath;
        }

        private async Task<StudentRegistration?> FindCurrentRegistrationAsync(ResidentProfile? resident)
        {
            if (resident == null) return null;

            return await _context.StudentRegistrations
                .Include(x => x.Documents)
                .Where(x => (!string.IsNullOrWhiteSpace(resident.UserId) && x.UserId == resident.UserId)
                    || (!string.IsNullOrWhiteSpace(resident.StudentCode) && x.StudentCode == resident.StudentCode))
                .OrderByDescending(x => x.SubmittedAt)
                .FirstOrDefaultAsync();
        }

        private async Task<string> SavePortraitPhotoAsync(IFormFile file, int registrationId)
        {
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            var folder = Path.Combine(_environment.WebRootPath, "uploads", "student-registrations", registrationId.ToString());
            Directory.CreateDirectory(folder);

            var safeFileName = $"PortraitPhoto_{Guid.NewGuid():N}{extension}";
            var fullPath = Path.Combine(folder, safeFileName);

            await using var stream = new FileStream(fullPath, FileMode.Create);
            await file.CopyToAsync(stream);

            return $"/uploads/student-registrations/{registrationId}/{safeFileName}";
        }

        private static int CalculateMonthCount(DateTime startDate, DateTime endDate)
        {
            var months = (endDate.Year - startDate.Year) * 12 + endDate.Month - startDate.Month;
            if (endDate.Day > startDate.Day) months++;
            return Math.Max(months, 1);
        }
    }
}
