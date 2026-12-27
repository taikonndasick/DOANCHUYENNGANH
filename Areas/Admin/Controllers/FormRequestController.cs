using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;
using QuanLyKTX.Services;
using System.Data;

namespace QuanLyKTX.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class FormRequestController : Controller
    {
        private readonly ApplicationDbContext _context;

        public FormRequestController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string? status = "Chờ duyệt", string? keyword = null)
        {
            var query = _context.StudentRequestForms
                .Where(x => x.FormType != "RaSom" && x.FormType != "VeTre" && x.FormType != "TamVangQuaDem")
                .Include(x => x.ResidentProfile)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(status) && status != "Tất cả")
            {
                query = query.Where(x => x.Status == status);
            }

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                keyword = keyword.Trim();
                query = query.Where(x => x.Title.Contains(keyword)
                    || x.FormType.Contains(keyword)
                    || x.Content.Contains(keyword)
                    || (x.ResidentProfile != null && x.ResidentProfile.FullName.Contains(keyword))
                    || (x.ResidentProfile != null && x.ResidentProfile.StudentCode != null && x.ResidentProfile.StudentCode.Contains(keyword)));
            }

            ViewBag.Status = status;
            ViewBag.Keyword = keyword;
            return View(await query.OrderByDescending(x => x.CreatedAt).ToListAsync());
        }

        public async Task<IActionResult> Details(int id)
        {
            var form = await _context.StudentRequestForms
                .Include(x => x.ResidentProfile)
                .ThenInclude(r => r!.Apartment)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (form == null || form.IsAbsence) return NotFound();
            ViewBag.AvailableBeds = await QuanLyKTX.Services.BedAllocation.AvailableBeds(_context).Include(x => x.Phong)
                .OrderBy(x => x.MaPhong).ThenBy(x => x.SoGiuong).ToListAsync();
            if (form.Status == "Danh sách chờ")
                ViewBag.WaitlistRooms = await QuanLyKTX.Services.BedAllocation.RoomsForAdmission(_context).Where(x => x.RoomTypeCapacity == form.RequestedRoomCapacity &&
                    x.Building!.AllowedGender == form.ResidentProfile!.Gender && x.CurrentOccupancy < x.MaxOccupancy &&
                    x.Status != "Bảo trì" && x.Status != "Ngưng sử dụng").OrderBy(x => x.ApartmentCode).ToListAsync();

            return View(form);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id, string? adminNote, int? queuedRoomId, int? maGiuong, bool rentReviewed = false)
        {
            var form = await _context.StudentRequestForms
                .Include(x => x.ResidentProfile)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (form == null || form.IsAbsence) return NotFound();
            if (form.FormType == "Sửa chữa") return RedirectToAction("Index", "Repair", new { requestId = id });
            if (form.FormType == "Kiến nghị") return Conflict("Dùng luồng xử lý phản ánh.");

            if (form.FormType == "Gia hạn") return await ApproveRenewal(form.Id, adminNote);

            if (form.FormType == "Trả phòng")
                return await ApproveCheckout(form.Id, adminNote, rentReviewed);

            if (form.FormType == "Chuyển phòng")
                return await ApproveTransfer(form.Id, adminNote);
            if (form.FormType == "Đăng ký phòng")
            {
                var result = await ApproveRoomRegistrationAsync(form.Id, adminNote, queuedRoomId, maGiuong);
                if (!result.Success)
                {
                    TempData["Error"] = result.Message;
                    return RedirectToAction(nameof(Details), new { id });
                }

                TempData["Success"] = result.Message;
                return RedirectToAction(nameof(Index));
            }

            if (form.Status != "Chờ duyệt" && form.Status != "Pending")
            {
                TempData["Error"] = "Biểu mẫu này đã được quản lý khác xử lý. Vui lòng tải lại danh sách.";
                return RedirectToAction(nameof(Details), new { id });
            }

            form.Status = "Đã duyệt";
            form.AdminNote = string.IsNullOrWhiteSpace(adminNote) ? "Đã duyệt biểu mẫu." : adminNote.Trim();
            form.ReviewedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã duyệt biểu mẫu.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int id, string? rejectReason)
        {
            var form = await _context.StudentRequestForms.FindAsync(id);
            if (form == null || form.IsAbsence) return NotFound();
            if (form.FormType == "Kiến nghị") return Conflict("Dùng luồng xử lý phản ánh.");

            if (form.Status is not ("Chờ duyệt" or "Pending" or "Danh sách chờ"))
            {
                TempData["Error"] = "Biểu mẫu này đã được xử lý trước đó nên không thể từ chối lại.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (form.FormType is "Chuyển phòng" or "Gia hạn" or "Trả phòng" or "Đăng ký phòng" &&
                string.IsNullOrWhiteSpace(rejectReason))
            {
                TempData["Error"] = "Vui lòng nhập lý do từ chối.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var reason = string.IsNullOrWhiteSpace(rejectReason) ? "Không hợp lệ" : rejectReason.Trim();
            var updated = await _context.StudentRequestForms.Where(x => x.Id == id &&
                    (x.Status == "Chờ duyệt" || x.Status == "Pending" || x.Status == "Danh sách chờ"))
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.Status, "Từ chối")
                    .SetProperty(x => x.RejectReason, reason).SetProperty(x => x.ReviewedAt, DateTime.Now));
            if (updated == 0)
            {
                TempData["Error"] = "Biểu mẫu vừa được xử lý bởi một thao tác khác.";
                return RedirectToAction(nameof(Details), new { id });
            }

            TempData["Success"] = "Đã từ chối biểu mẫu.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReviewFeedback(int id, bool close, string? response)
        {
            var feedback = _context.StudentRequestForms.Where(x => x.Id == id && x.FormType == "Kiến nghị");
            int updated;
            if (close)
            {
                if (string.IsNullOrWhiteSpace(response))
                {
                    TempData["Error"] = "Vui lòng gửi phản hồi trước khi đóng.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                updated = await feedback.Where(x => x.Status == "Đang xử lý")
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(x => x.Status, "Đã đóng")
                        .SetProperty(x => x.AdminNote, response.Trim())
                        .SetProperty(x => x.ReviewedAt, DateTime.Now));
            }
            else
            {
                updated = await feedback.Where(x => x.Status == "Đã tiếp nhận" || x.Status == "Chờ duyệt")
                    .ExecuteUpdateAsync(update => update.SetProperty(x => x.Status, "Đang xử lý"));
            }

            if (updated == 0)
                TempData["Error"] = "Trạng thái phản ánh đã thay đổi hoặc phản ánh không tồn tại.";
            return RedirectToAction(nameof(Details), new { id });
        }
        private async Task<IActionResult> ApproveRenewal(int id, string? adminNote)
        {
            IActionResult Failure(string message)
            {
                TempData["Error"] = message;
                return RedirectToAction(nameof(Details), new { id });
            }

            _context.ChangeTracker.Clear();
            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var form = await _context.StudentRequestForms.Include(x => x.RegistrationPeriod).SingleOrDefaultAsync(x => x.Id == id);
                if (form == null) return NotFound();
                var period = form.RegistrationPeriod;
                if (form.FormType != "Gia hạn" || form.Status != "Chờ duyệt" ||
                    period?.Purpose != "Renewal")
                    return Failure("Đơn gia hạn đã xử lý hoặc thiếu thông tin đợt.");

                var now = DateTime.Now;
                var today = DateOnly.FromDateTime(now);
                var contract = await _context.ResidenceContracts.SingleOrDefaultAsync(x => x.Id == form.RenewalContractId && x.ResidentProfileId == form.ResidentProfileId &&
                    x.Status == "Active" && x.EndDate >= today);
                if (contract == null || period.ResidenceEnd <= contract.EndDate || period.ResidenceStart > contract.EndDate.AddDays(1) ||
                    await _context.Invoices.AnyAsync(x => x.ResidentProfileId == form.ResidentProfileId &&
                        x.Status == "Unpaid" && x.DueDate < now))
                    return Failure("Hợp đồng hoặc công nợ hiện không đủ điều kiện gia hạn.");

                var nextMonth = MonthlyBilling.Period(contract.EndDate.AddDays(1));
                contract.EndDate = period.ResidenceEnd;
                var renewalInvoice = MonthlyBilling.Create(contract, nextMonth);
                var billedAmount = await _context.Invoices.Where(x => x.ResidenceContractId == contract.Id &&
                        x.BillingPeriod == nextMonth && x.InvoiceKind == "TienPhong" && x.Status != "Cancelled")
                    .Select(x => (decimal?)x.TotalAmount).SingleOrDefaultAsync();
                var legacyBilling = await MonthlyBilling.LegacyRentInvoices(_context.Invoices, contract).AnyAsync();
                var rentMessage = "Đã gia hạn hợp đồng.";
                if (billedAmount == null && !legacyBilling)
                {
                    _context.Invoices.Add(renewalInvoice);
                    rentMessage += " Đã lập hóa đơn tiền phòng kỳ mới.";
                }
                else if (legacyBilling || billedAmount != renewalInvoice.TotalAmount)
                {
                    rentMessage += " Đối soát kỳ đã phát hành với mức tiền phòng sau gia hạn; hóa đơn cũ được giữ nguyên.";
                }
                _context.Notifications.Add(new Notification
                {
                    RecipientResidentId = form.ResidentProfileId,
                    Title = "Gia hạn hợp đồng thành công",
                    Content = $"Hợp đồng {contract.ContractNumber} đã được gia hạn tới {contract.EndDate:dd/MM/yyyy}."
                });
                form.Status = "Đã duyệt";
                form.ReviewedAt = now;
                form.AdminNote = string.IsNullOrWhiteSpace(adminNote) ? rentMessage : $"{adminNote.Trim()} {rentMessage}";
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                TempData["Success"] = form.AdminNote;
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
            {
                return Failure("Đơn hoặc hợp đồng đang được cập nhật. Vui lòng kiểm tra lại.");
            }
        }

        private async Task<IActionResult> ApproveCheckout(int id, string? adminNote, bool rentReviewed)
        {
            IActionResult Failure(string message)
            {
                TempData["Error"] = message;
                return RedirectToAction(nameof(Details), new { id });
            }

            _context.ChangeTracker.Clear();
            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var form = await _context.StudentRequestForms.Include(x => x.ResidentProfile)
                    .ThenInclude(x => x!.Apartment).SingleOrDefaultAsync(x => x.Id == id);
                if (form == null) return NotFound();
                if (form.FormType != "Trả phòng" || form.Status is not ("Chờ duyệt" or "Pending"))
                    return Failure("Đơn trả phòng đã được xử lý.");

                var resident = form.ResidentProfile;
                var room = resident?.Apartment;
                if (resident == null || room == null)
                    return Failure("Sinh viên không có phòng đang cư trú.");

                var plannedDate = ExtractDateValue(form.Content, "Ngày trả dự kiến:");
                if (plannedDate == null || plannedDate.Value.Date > DateTime.Today)
                    return Failure("Chỉ thanh lý từ ngày trả phòng dự kiến. Đơn thiếu ngày cần được gửi lại.");

                var contract = await _context.ResidenceContracts.SingleOrDefaultAsync(x =>
                    x.ResidentProfileId == resident.Id && x.ApartmentId == room.Id && x.Status == "Active");
                if (contract == null)
                    return Failure("Sinh viên chưa có hợp đồng cư trú hiệu lực trong hệ thống.");

                var unpaid = await _context.Invoices.AnyAsync(x => x.Status != "Paid" && x.Status != "Cancelled" &&
                    (x.ResidentProfileId == resident.Id ||
                        (x.UtilityReading != null && x.UtilityReading.ApartmentId == room.Id)));
                if (unpaid) return Failure("Còn công nợ cá nhân hoặc hóa đơn điện nước của phòng chưa thanh toán.");

                var history = await _context.ResidenceHistories.SingleOrDefaultAsync(x =>
                    x.ResidenceContractId == contract.Id && x.ApartmentId == room.Id && x.MovedOutAt == null);
                if (history == null) return Failure("Không tìm thấy lượt cư trú đang mở.");
                var handedOverAt = await _context.RoomHandovers.Where(x => x.ResidenceHistoryId == history.Id &&
                        x.Kind == "CheckOut" && x.ConfirmedAt != null)
                    .Select(x => (DateTime?)x.CreatedAt).SingleOrDefaultAsync();
                if (handedOverAt == null)
                    return Failure("Cần biên bản kiểm kê trả phòng trước khi thanh lý.");

                var actualEnd = DateOnly.FromDateTime(handedOverAt.Value);
                if (actualEnd < contract.StartDate)
                    return Failure("Ngày bàn giao trả phòng trước ngày bắt đầu hợp đồng. Vui lòng đối soát.");
                var finalMonth = MonthlyBilling.Period(actualEnd < contract.EndDate ? actualEnd : contract.EndDate);
                var finalInvoice = MonthlyBilling.Create(contract, finalMonth, actualEnd);
                var issued = _context.Invoices.Where(x => x.ResidenceContractId == contract.Id &&
                    x.InvoiceKind == "TienPhong" && x.Status != "Cancelled");
                var billed = await issued.Where(x => x.BillingPeriod == finalMonth)
                    .Select(x => (decimal?)x.TotalAmount).SingleOrDefaultAsync();
                var legacyBilling = await MonthlyBilling.LegacyRentInvoices(_context.Invoices, contract).AnyAsync();
                var laterBilling = await issued.AnyAsync(x => x.BillingPeriod > finalMonth);
                var needsReview = legacyBilling || laterBilling || (billed.HasValue && billed.Value != finalInvoice.TotalAmount);

                if (needsReview && (!rentReviewed || string.IsNullOrWhiteSpace(adminNote)))
                {
                    return Failure($"{finalInvoice.Description} Tiền phòng kỳ cuối theo số ngày là {finalInvoice.TotalAmount:N0} đ. " +
                        "Có hóa đơn đã phát hành cần đối soát. Hãy ghi kết quả đối soát và đánh dấu xác nhận trước khi thanh lý.");
                }

                if (billed == null && !legacyBilling)
                {
                    _context.Invoices.Add(finalInvoice);
                    if (finalInvoice.TotalAmount > 0)
                    {
                        _context.Notifications.Add(new Notification
                        {
                            RecipientResidentId = resident.Id,
                            Title = "Hóa đơn tiền phòng kỳ cuối",
                            Content = finalInvoice.Description!
                        });
                        await _context.SaveChangesAsync();
                        await transaction.CommitAsync();
                        return Failure("Đã lập hóa đơn tiền phòng kỳ cuối theo ngày bàn giao. Cần thanh toán hóa đơn trước khi thanh lý.");
                    }
                }

                var now = DateTime.Now;
                history.MovedOutAt = now;
                history.MoveOutReason = "Trả phòng";
                await QuanLyKTX.Services.BedAllocation.Release(_context, contract.MaGiuong);
                contract.Status = "Closed";
                resident.ApartmentId = null;
                resident.Status = "Đã rời KTX";
                room.CurrentOccupancy = await _context.ResidentProfiles.CountAsync(x => x.Id != resident.Id &&
                    x.ApartmentId == room.Id &&
                    (x.Status == "Đang ở" || x.Status == "Active" || x.Status == "Chờ ký" || x.Status == "Chờ thanh toán"));
                if (room.Status is not ("Bảo trì" or "Ngưng sử dụng"))
                    room.Status = room.CurrentOccupancy >= room.MaxOccupancy ? "Đã đầy" : "Còn chỗ";

                form.Status = "Đã xử lý";
                form.AdminNote = string.IsNullOrWhiteSpace(adminNote) ? "Đã thanh lý hợp đồng và trả phòng." : adminNote.Trim();
                form.ReviewedAt = now;
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                TempData["Success"] = "Đã thanh lý hợp đồng và trả phòng.";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
            {
                return Failure("Dữ liệu công nợ hoặc phòng đang được cập nhật. Vui lòng kiểm tra lại.");
            }
        }

        private async Task<IActionResult> ApproveTransfer(int id, string? adminNote)
        {
            IActionResult Failure(string message)
            {
                TempData["Error"] = message;
                return RedirectToAction(nameof(Details), new { id });
            }

            _context.ChangeTracker.Clear();
            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var form = await _context.StudentRequestForms.Include(x => x.ResidentProfile)
                    .ThenInclude(x => x!.Apartment).SingleOrDefaultAsync(x => x.Id == id);
                if (form == null) return NotFound();
                if (form.FormType != "Chuyển phòng" || form.Status is not ("Chờ duyệt" or "Pending"))
                    return Failure("Đơn chuyển phòng đã được xử lý.");

                var resident = form.ResidentProfile;
                var source = resident?.Apartment;
                var targetId = ExtractIntValue(form.Content, "MaPhongDich:");
                var target = await _context.Apartments.Include(x => x.Building).SingleOrDefaultAsync(x => x.Id == targetId);
                if (resident == null || source == null || target == null || source.Id == target.Id ||
                    source.ApartmentType != target.ApartmentType || source.RoomPrice != target.RoomPrice ||
                    target.Building?.AllowedGender == null || target.Building.AllowedGender != resident.Gender ||
                    target.Status is "Bảo trì" or "Ngưng sử dụng")
                    return Failure("Phòng đích không phù hợp hoặc đơn cũ chưa có thông tin phòng đích.");

                var minimumEnd = DateOnly.FromDateTime(DateTime.Today.AddDays(30));
                var contract = await _context.ResidenceContracts.SingleOrDefaultAsync(x =>
                    x.ResidentProfileId == resident.Id && x.Status == "Active" && x.ApartmentId == source.Id);
                if (contract == null || contract.EndDate < minimumEnd ||
                    await _context.Invoices.AnyAsync(x => x.Status == "Unpaid" && (x.ResidentProfileId == resident.Id ||
                        (x.UtilityReading != null && x.UtilityReading.ApartmentId == source.Id))))
                    return Failure("Cần hợp đồng còn ít nhất 30 ngày và thanh toán hết hóa đơn trước khi chuyển.");

                var occupants = _context.ResidentProfiles.Where(x =>
                    x.Status == "Đang ở" || x.Status == "Active" || x.Status == "Chờ ký" || x.Status == "Chờ thanh toán");
                var targetCount = await occupants.CountAsync(x => x.ApartmentId == target.Id);
                if (targetCount >= target.MaxOccupancy)
                    return Failure("Phòng đích đã hết chỗ.");

                var history = await _context.ResidenceHistories.SingleOrDefaultAsync(x =>
                    x.ResidenceContractId == contract.Id && x.ApartmentId == source.Id && x.MovedOutAt == null);
                if (history == null)
                    return Failure("Không tìm thấy lượt cư trú đang mở của phòng hiện tại.");
                if (!await _context.RoomHandovers.AnyAsync(x => x.ResidenceHistoryId == history.Id &&
                    x.Kind == "CheckOut" && x.ConfirmedAt != null))
                    return Failure("Cần biên bản kiểm kê phòng cũ trước khi chuyển.");

                var now = DateTime.Now;
                var bed = await QuanLyKTX.Services.BedAllocation.Reserve(_context, target.Id, form.MaGiuongDich);
                if (bed == null) return Failure("Giường đích không còn trống. Vui lòng gửi lại yêu cầu.");
                await QuanLyKTX.Services.BedAllocation.Release(_context, contract.MaGiuong);
                contract.MaGiuong = bed.MaGiuong;
                bed.TrangThai = "Het";
                history.MovedOutAt = now;
                history.MoveOutReason = "Chuyển phòng";
                // Close the existing row before inserting a new open row under the unique index.
                await _context.SaveChangesAsync();

                var newHistory = new ResidenceHistory
                {
                    MaGiuong = contract.MaGiuong,
                    ResidenceContractId = contract.Id,
                    ApartmentId = target.Id,
                    MovedInAt = now
                };
                _context.ResidenceHistories.Add(newHistory);
                await QuanLyKTX.Services.HandoverRecords.OpenCheckIn(
                    _context, newHistory, User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value);
                resident.ApartmentId = target.Id;
                contract.ApartmentId = target.Id;
                target.CurrentOccupancy = targetCount + 1;
                source.CurrentOccupancy = await occupants.CountAsync(x => x.Id != resident.Id && x.ApartmentId == source.Id);
                target.Status = target.CurrentOccupancy == target.MaxOccupancy ? "Đã đầy" : "Còn chỗ";
                if (source.Status is not ("Bảo trì" or "Ngưng sử dụng"))
                    source.Status = source.CurrentOccupancy >= source.MaxOccupancy ? "Đã đầy" : "Còn chỗ";

                form.Status = "Đã duyệt";
                form.AdminNote = string.IsNullOrWhiteSpace(adminNote) ? $"Đã chuyển sang phòng {target.ApartmentCode}." : adminNote.Trim();
                form.ReviewedAt = now;
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                TempData["Success"] = "Đã duyệt và chuyển phòng.";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
            {
                return Failure("Dữ liệu phòng hoặc đơn đang được cập nhật. Vui lòng kiểm tra lại.");
            }
        }

        private async Task<(bool Success, string Message)> ApproveRoomRegistrationAsync(int formId, string? adminNote, int? queuedRoomId, int? maGiuong)
        {
            _context.ChangeTracker.Clear();
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var currentForm = await _context.StudentRequestForms
                    .Include(x => x.ResidentProfile)
                    .FirstOrDefaultAsync(x => x.Id == formId);

                if (currentForm == null)
                {
                    return (false, "Không tìm thấy biểu mẫu đăng ký phòng.");
                }

                if (currentForm.Status is not ("Chờ duyệt" or "Pending" or "Danh sách chờ"))
                {
                    return (false, "Biểu mẫu này đã được quản lý khác xử lý. Không tạo thêm hóa đơn hoặc cập nhật phòng lần nữa.");
                }

                if (currentForm.ResidentProfile == null)
                {
                    return (false, "Không tìm thấy hồ sơ sinh viên của biểu mẫu này.");
                }

                var queued = currentForm.Status == "Danh sách chờ";
                if (queued && await _context.StudentRequestForms.AnyAsync(x => x.FormType == "Đăng ký phòng" &&
                    x.Status == "Danh sách chờ" && x.RequestedRoomCapacity == currentForm.RequestedRoomCapacity &&
                    x.ResidentProfile!.Gender == currentForm.ResidentProfile.Gender &&
                    (x.CreatedAt < currentForm.CreatedAt || (x.CreatedAt == currentForm.CreatedAt && x.Id < currentForm.Id))))
                    return (false, "Cần xử lý sinh viên đứng trước trong hàng chờ cùng loại phòng và giới tính.");

                var roomId = queued ? queuedRoomId : ExtractIntValue(currentForm.Content, "MaPhong:");
                if (roomId == null)
                {
                    return (false, "Không đọc được mã phòng trong biểu mẫu đăng ký phòng.");
                }

                var room = await _context.Apartments
                    .Include(x => x.Building)
                    .FirstOrDefaultAsync(x => x.Id == roomId.Value);

                if (room == null)
                {
                    return (false, "Phòng sinh viên đăng ký không tồn tại hoặc đã bị xóa.");
                }

                if (queued && room.RoomTypeCapacity != currentForm.RequestedRoomCapacity)
                    return (false, "Phòng không đúng loại sinh viên đang chờ.");

                if (room.Status == "Bảo trì" || room.Status == "Ngưng sử dụng")
                {
                    return (false, "Phòng này đang bảo trì/ngưng sử dụng nên không thể duyệt đăng ký.");
                }

                var resident = await _context.ResidentProfiles.FirstOrDefaultAsync(x => x.Id == currentForm.ResidentProfileId);
                if (resident == null)
                {
                    return (false, "Không tìm thấy sinh viên cần phân phòng.");
                }

                if (room.Building?.AllowedGender == null || room.Building.AllowedGender != resident.Gender)
                {
                    return (false, "Tòa nhà chưa được cấu hình hoặc không phù hợp với giới tính của sinh viên.");
                }

                if (resident.ApartmentId.HasValue && (resident.Status == "Đang ở" || resident.Status == "Chờ thanh toán" || resident.Status == "Chờ ký" || resident.Status == "Active"))
                {
                    return (false, "Sinh viên này hiện đã có phòng ở hoặc đang chờ thanh toán nhận phòng. Không thể duyệt thêm phòng mới.");
                }

                var currentOccupancy = await _context.ResidentProfiles
                    .CountAsync(x => x.ApartmentId == room.Id && (x.Status == "Đang ở" || x.Status == "Chờ thanh toán" || x.Status == "Chờ ký" || x.Status == "Active"));

                if (currentOccupancy >= room.MaxOccupancy)
                {
                    room.CurrentOccupancy = currentOccupancy;
                    room.Status = "Đã đầy";
                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                    return (false, "Phòng đã đủ người nên không thể duyệt đăng ký.");
                }

                var startDate = ExtractDateValue(currentForm.Content, "NgayBatDau:") ?? DateTime.Today;
                var endDate = ExtractDateValue(currentForm.Content, "NgayKetThuc:") ?? startDate.AddYears(1);
                var numberOfMonths = ExtractIntValue(currentForm.Content, "SoThang:") ?? CalculateMonthCount(startDate, endDate);

                if (endDate <= DateTime.Today || endDate <= startDate)
                    return (false, "Kỳ lưu trú không hợp lệ hoặc đã kết thúc.");

                if (queued)
                    currentForm.Content = $"MaPhong: {room.Id}\n{currentForm.Content}";
                var monthlyPrice = room.RoomPrice;
                var bed = await QuanLyKTX.Services.BedAllocation.Reserve(_context, room.Id, maGiuong);
                if (bed == null) return (false, "Chọn giường còn trống thuộc đúng phòng đăng ký.");

                resident.ApartmentId = room.Id;

                room.CurrentOccupancy = currentOccupancy + 1;
                room.Status = room.CurrentOccupancy >= room.MaxOccupancy ? "Đã đầy" : "Còn chỗ";

                var newContract = new ResidenceContract
                {
                    ContractNumber = $"KTX-{currentForm.Id:D8}",
                    MaGiuong = bed.MaGiuong,
                    ResidentProfileId = resident.Id,
                    ApartmentId = room.Id,
                    RoomRegistrationRequestId = currentForm.Id,
                    StartDate = DateOnly.FromDateTime(startDate),
                    EndDate = DateOnly.FromDateTime(endDate),
                    MonthlyPrice = monthlyPrice
                };
                _context.ResidenceContracts.Add(newContract);
                var invoice = MonthlyBilling.Create(newContract, newContract.StartDate);
                invoice.InvoiceCode = "INV" + DateTime.Now.Ticks.ToString()[^8..];
                invoice.RoomRegistrationRequestId = currentForm.Id;
                invoice.DueDate = DateTime.Now.AddDays(5);
                invoice.Description += $" Phòng {room.ApartmentCode}, giường {bed.SoGiuong}.";
                resident.Status = invoice.TotalAmount == 0 ? "Chờ ký" : "Chờ thanh toán";
                _context.Invoices.Add(invoice);

                currentForm.Status = "Đã duyệt";
                currentForm.AdminNote = string.IsNullOrWhiteSpace(adminNote)
                    ? $"Đã duyệt đăng ký phòng {room.ApartmentCode}. Hệ thống đã tạo hóa đơn nhận phòng ở trạng thái chờ thanh toán."
                    : adminNote.Trim();
                currentForm.ReviewedAt = DateTime.Now;
                if (queued)
                    _context.Notifications.Add(new Notification
                    {
                        RecipientResidentId = resident.Id,
                        Title = "Đã có phòng từ danh sách chờ",
                        Content = $"Bạn đã được giữ chỗ tại phòng {room.ApartmentCode}. Vui lòng thanh toán trước {invoice.DueDate:dd/MM/yyyy HH:mm}."
                    });

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return (true, "Đã duyệt đăng ký phòng và tạo hóa đơn nhận phòng ở trạng thái chờ thanh toán.");
            }
            catch
            {
                // Disposing the transaction rolls back any uncommitted changes.
                return (false, "Có lỗi xảy ra khi duyệt đăng ký phòng và tạo hóa đơn.");
            }
        }

        private static int? ExtractIntValue(string? content, string prefix)
        {
            if (string.IsNullOrWhiteSpace(content)) return null;

            var lines = content.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var line in lines)
            {
                if (line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    var value = line.Replace(prefix, "", StringComparison.OrdinalIgnoreCase).Trim();
                    if (int.TryParse(value, out var result)) return result;
                }
            }

            return null;
        }

        private static decimal? ExtractDecimalValue(string? content, string prefix)
        {
            if (string.IsNullOrWhiteSpace(content)) return null;

            var lines = content.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var line in lines)
            {
                if (line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    var value = line.Replace(prefix, "", StringComparison.OrdinalIgnoreCase)
                        .Replace("đ", "")
                        .Replace(",", "")
                        .Trim();

                    if (decimal.TryParse(value, out var result)) return result;
                }
            }

            return null;
        }

        private static DateTime? ExtractDateValue(string? content, string prefix)
        {
            if (string.IsNullOrWhiteSpace(content)) return null;

            var lines = content.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var line in lines)
            {
                if (line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    var value = line.Replace(prefix, "", StringComparison.OrdinalIgnoreCase).Trim();
                    if (DateTime.TryParseExact(value, new[] { "yyyy-MM-dd", "dd/MM/yyyy" },
                        System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var date))
                        return date;
                }
            }

            return null;
        }

        private static int CalculateMonthCount(DateTime startDate, DateTime endDate)
        {
            var months = (endDate.Year - startDate.Year) * 12 + endDate.Month - startDate.Month;
            if (endDate.Day > startDate.Day) months++;
            return Math.Max(months, 1);
        }
    }
}
