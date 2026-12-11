using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class BuildingController : Controller
    {
        private readonly ApplicationDbContext _context;

        public BuildingController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string? keyword, string? status, string? genderTarget, int page = 1, int pageSize = 20)
        {
            page = page < 1 ? 1 : page;
            pageSize = pageSize <= 0 ? 20 : pageSize;

            var query = _context.Buildings
                .Include(b => b.Apartments)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                keyword = keyword.Trim();
                query = query.Where(b =>
                    b.Code.Contains(keyword) ||
                    b.Name.Contains(keyword) ||
                    (b.Address != null && b.Address.Contains(keyword)) ||
                    (b.Description != null && b.Description.Contains(keyword)) ||
                    b.Status.Contains(keyword));
            }

            if (!string.IsNullOrWhiteSpace(status) && status != "Tất cả")
            {
                query = query.Where(b => b.Status == status);
            }

            if (genderTarget is "Nam" or "Nữ")
            {
                query = query.Where(b => b.AllowedGender == genderTarget);
            }

            var totalCount = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
            if (page > totalPages) page = totalPages;

            var data = await query
                .OrderBy(b => b.Code)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Keyword = keyword;
            ViewBag.Status = status;
            ViewBag.GenderTarget = genderTarget;
            ViewBag.CurrentPage = page;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalCount = totalCount;

            return View(data);
        }

        public IActionResult Create() => View(new Building { Status = "Đang hoạt động" });

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(Building model)
        {
            if (model.AllowedGender is not ("Nam" or "Nữ"))
                ModelState.AddModelError(nameof(model.AllowedGender), "Vui lòng chọn tòa nam hoặc tòa nữ.");

            if (ModelState.IsValid)
            {
                _context.Buildings.Add(model);
                _context.SaveChanges();
                return RedirectToAction(nameof(Index));
            }
            return View(model);
        }

        public IActionResult Edit(int id)
        {
            var building = _context.Buildings.Find(id);
            if (building == null) return NotFound();
            return View(building);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Building model)
        {
            if (model.AllowedGender is not ("Nam" or "Nữ"))
                ModelState.AddModelError(nameof(model.AllowedGender), "Vui lòng chọn tòa nam hoặc tòa nữ.");

            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var building = await _context.Buildings.FindAsync(model.Id);
                if (building == null) return NotFound();

                if (building.AllowedGender != model.AllowedGender &&
                    await _context.ResidentProfiles.AnyAsync(x => x.Apartment != null &&
                        x.Apartment.BuildingId == model.Id && (x.Gender == null || x.Gender != model.AllowedGender) &&
                        (x.Status == "Đang ở" || x.Status == "Active" || x.Status == "Chờ thanh toán" || x.Status == "Chờ ký")))
                    ModelState.AddModelError(nameof(model.AllowedGender), "Tòa nhà đang có sinh viên thuộc nhóm giới tính khác.");

                if (ModelState.IsValid)
                {
                    building.Code = model.Code;
                    building.Name = model.Name;
                    building.Address = model.Address;
                    building.TotalFloors = model.TotalFloors;
                    building.Description = model.Description;
                    building.Status = model.Status;
                    building.AllowedGender = model.AllowedGender;
                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                    return RedirectToAction(nameof(Index));
                }
            }
            catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
            {
                ModelState.AddModelError(string.Empty, "Dữ liệu tòa nhà đang được cập nhật. Vui lòng lưu lại.");
            }

            return View(model);
        }
    }
}
