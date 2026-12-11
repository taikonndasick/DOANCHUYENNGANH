using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class RoomController : Controller
    {
        private readonly ApplicationDbContext _context;

        public RoomController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string? keyword, int? buildingId, string? roomType, string? status, int? floor, int page = 1, int pageSize = 50)
        {
            page = page < 1 ? 1 : page;
            pageSize = pageSize <= 0 ? 50 : pageSize;

            var query = _context.Apartments
                .Include(r => r.Building)
                .Include(r => r.Residents)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                keyword = keyword.Trim();
                query = query.Where(r =>
                    r.ApartmentCode.Contains(keyword) ||
                    r.ApartmentType.Contains(keyword) ||
                    r.Status.Contains(keyword) ||
                    (r.Note != null && r.Note.Contains(keyword)) ||
                    (r.Building != null && r.Building.Name.Contains(keyword)) ||
                    (r.Building != null && r.Building.Code.Contains(keyword)));
            }

            if (buildingId.HasValue && buildingId.Value > 0)
            {
                query = query.Where(r => r.BuildingId == buildingId.Value);
            }

            if (!string.IsNullOrWhiteSpace(roomType) && roomType != "Tất cả")
            {
                query = query.Where(r => r.ApartmentType == roomType);
            }

            if (!string.IsNullOrWhiteSpace(status) && status != "Tất cả")
            {
                query = query.Where(r => r.Status == status);
            }

            if (floor.HasValue && floor.Value > 0)
            {
                query = query.Where(r => r.Floor == floor.Value);
            }

            var totalCount = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
            if (page > totalPages) page = totalPages;

            var data = await query
                .OrderBy(r => r.ApartmentCode)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            await LoadRoomFilters(buildingId, roomType);
            ViewBag.Keyword = keyword;
            ViewBag.BuildingId = buildingId;
            ViewBag.RoomType = roomType;
            ViewBag.Status = status;
            ViewBag.Floor = floor;
            ViewBag.CurrentPage = page;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalCount = totalCount;

            return View(data);
        }

        public IActionResult Create()
        {
            LoadBuildingSelectList();
            return View(new Apartment());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Create(Apartment model) => SaveRoom(model, creating: true);

        public IActionResult Edit(int id)
        {
            var room = _context.Apartments.Find(id);
            if (room == null) return NotFound();
            LoadBuildingSelectList(room.BuildingId);
            return View(room);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Edit(Apartment model) => SaveRoom(model, creating: false);

        private async Task<IActionResult> SaveRoom(Apartment model, bool creating)
        {
            ModelState.Remove(nameof(model.ApartmentType));
            ModelState.Remove(nameof(model.MaxOccupancy));
            ModelState.Remove(nameof(model.RoomPrice));

            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var room = creating ? new Apartment() : await _context.Apartments.FindAsync(model.Id);
                if (room == null) return NotFound();

                var type = model.RoomTypeCapacity.HasValue
                    ? await _context.RoomTypes.FindAsync(model.RoomTypeCapacity.Value)
                    : null;
                var building = await _context.Buildings.FindAsync(model.BuildingId);

                if (type?.MonthlyPrice == null)
                    ModelState.AddModelError(nameof(model.RoomTypeCapacity), "Vui lòng chọn loại phòng đã cấu hình giá.");
                if (building == null)
                    ModelState.AddModelError(nameof(model.BuildingId), "Tòa nhà không tồn tại.");
                else if (model.Floor is not > 0 || model.Floor > building.TotalFloors)
                    ModelState.AddModelError(nameof(model.Floor), "Tầng phải nằm trong phạm vi của tòa nhà.");

                var occupants = _context.ResidentProfiles.Where(x => x.ApartmentId == room.Id &&
                    (x.Status == "Đang ở" || x.Status == "Chờ thanh toán" || x.Status == "Chờ ký" || x.Status == "Active"));
                var occupancy = creating ? 0 : await occupants.CountAsync();

                if (type != null && occupancy > type.Capacity)
                    ModelState.AddModelError(nameof(model.RoomTypeCapacity), $"Phòng đang giữ {occupancy} chỗ, vượt sức chứa loại phòng.");
                if (!creating && room.BuildingId != model.BuildingId && occupancy > 0)
                    ModelState.AddModelError(nameof(model.BuildingId), "Không thể đổi tòa nhà của phòng đang có người hoặc giữ chỗ.");
                if (await _context.Apartments.AnyAsync(x => x.BuildingId == model.BuildingId &&
                    x.ApartmentCode == model.ApartmentCode && (creating || x.Id != model.Id)))
                    ModelState.AddModelError(nameof(model.ApartmentCode), "Mã phòng đã tồn tại trong tòa nhà.");

                if (ModelState.IsValid && type?.MonthlyPrice is decimal price)
                {
                    room.BuildingId = model.BuildingId;
                    room.ApartmentCode = model.ApartmentCode;
                    room.RoomTypeCapacity = type.Capacity;
                    room.ApartmentType = type.Name;
                    room.Floor = model.Floor;
                    room.MaxOccupancy = type.Capacity;
                    room.CurrentOccupancy = occupancy;
                    room.RoomPrice = price;
                    room.Note = model.Note;
                    room.Status = model.Status is "Bảo trì" or "Ngưng sử dụng"
                        ? model.Status
                        : occupancy >= type.Capacity ? "Đã đầy" : "Còn chỗ";

                    if (creating) _context.Apartments.Add(room);
                    await _context.SaveChangesAsync();
                    await QuanLyKTX.Services.BedAllocation.Synchronize(_context, room);
                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                    return RedirectToAction(nameof(Index));
                }
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(nameof(model.RoomTypeCapacity), ex.Message);
            }
            catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
            {
                ModelState.AddModelError(string.Empty, "Dữ liệu phòng đang được cập nhật. Vui lòng lưu lại.");
            }

            LoadBuildingSelectList(model.BuildingId);
            return View(creating ? nameof(Create) : nameof(Edit), model);
        }

        public async Task<IActionResult> Types() =>
            View(await _context.RoomTypes.OrderBy(x => x.Capacity).ToListAsync());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdatePrice(RoomType model)
        {
            if (!ModelState.IsValid || model.MonthlyPrice == null)
            {
                TempData["RoomTypeError"] = "Vui lòng nhập đơn giá hợp lệ.";
                return RedirectToAction(nameof(Types));
            }

            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var type = await _context.RoomTypes.FindAsync(model.Capacity);
                if (type == null) return NotFound();

                type.MonthlyPrice = model.MonthlyPrice;
                await _context.Apartments.Where(x => x.RoomTypeCapacity == type.Capacity)
                    .ExecuteUpdateAsync(x => x.SetProperty(room => room.RoomPrice, model.MonthlyPrice.Value));
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
            {
                TempData["RoomTypeError"] = "Dữ liệu phòng đang được cập nhật. Vui lòng lưu lại.";
            }

            return RedirectToAction(nameof(Types));
        }

        private void LoadBuildingSelectList(int? selectedBuildingId = null)
        {
            var buildings = _context.Buildings.OrderBy(b => b.Code).ToList();
            ViewBag.BuildingId = new SelectList(buildings, "Id", "Name", selectedBuildingId);
        }

        private async Task LoadRoomFilters(int? selectedBuildingId = null, string? selectedRoomType = null)
        {
            var buildings = await _context.Buildings.OrderBy(b => b.Code).ToListAsync();
            ViewBag.Buildings = new SelectList(buildings, "Id", "Name", selectedBuildingId);

            var roomTypes = await _context.Apartments
                .Select(a => a.ApartmentType)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync();
            ViewBag.RoomTypes = new SelectList(roomTypes, selectedRoomType);
        }
    }
}
