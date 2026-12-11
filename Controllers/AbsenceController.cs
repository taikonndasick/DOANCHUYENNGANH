using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Controllers;

[Authorize(Roles = "Admin,Technician,User")]
public class AbsenceController(ApplicationDbContext db) : Controller
{
    [Authorize(Roles = "User")]
    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return View(await db.DangKyRaVaoTamVangs.Where(x => x.SinhVien!.UserId == userId)
            .OrderByDescending(x => x.MaDangKy).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "User")]
    public async Task<IActionResult> Create(string? type, DateTime from, DateTime until, string? reason)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var resident = await db.ResidentProfiles.SingleOrDefaultAsync(x => x.UserId == userId);
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (resident == null || !await db.ResidenceContracts.AnyAsync(x => x.ResidentProfileId == resident.Id &&
            x.Status == "Active" && x.StartDate <= today && x.EndDate >= today)) return Forbid();
        if (!ModelState.IsValid || type is not ("RaSom" or "VeTre" or "TamVangQuaDem") ||
            from == default || until < from || until <= DateTime.Now || string.IsNullOrWhiteSpace(reason) || reason.Length > 1000)
        {
            TempData["Error"] = "Chọn loại đơn, thời gian hợp lệ và nhập lý do tối đa 1000 ký tự.";
            return RedirectToAction(nameof(Index));
        }
        db.DangKyRaVaoTamVangs.Add(new DangKyRaVaoTamVang
        {
            MaSinhVien = resident.Id, LoaiDangKy = type, ThoiGianBatDau = from,
            ThoiGianKetThuc = until, LyDo = reason.Trim()
        });
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "User")]
    public async Task<IActionResult> Cancel(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var count = await db.DangKyRaVaoTamVangs.Where(x => x.MaDangKy == id &&
            x.SinhVien!.UserId == userId && x.TrangThai == "ChoDuyet")
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.TrangThai, "DaHuy"));
        if (count != 1) return Conflict("Đơn không còn ở trạng thái chờ duyệt.");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Review(bool activeOnly = false)
    {
        var now = DateTime.Now;
        return View(await db.DangKyRaVaoTamVangs.Include(x => x.SinhVien).ThenInclude(x => x!.Apartment)
            .Where(x => !activeOnly || (x.TrangThai == "DaDuyet" && x.ThoiGianBatDau <= now && x.ThoiGianKetThuc >= now))
            .OrderByDescending(x => x.MaDangKy).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Decide(int id, bool approve, string? reason)
    {
        if (!approve && (string.IsNullOrWhiteSpace(reason) || reason.Length > 500))
            return BadRequest("Nhập lý do từ chối tối đa 500 ký tự.");
        var now = DateTime.Now;
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var item = await db.DangKyRaVaoTamVangs.SingleOrDefaultAsync(x => x.MaDangKy == id && x.TrangThai == "ChoDuyet");
        if (item == null || item.ThoiGianKetThuc <= now) return Conflict("Đơn đã xử lý hoặc hết thời gian xin phép.");
        item.TrangThai = approve ? "DaDuyet" : "TuChoi";
        item.MaNguoiDuyet = User.FindFirstValue(ClaimTypes.NameIdentifier);
        item.NgayDuyet = now;
        item.LyDoTuChoi = approve ? null : reason!.Trim();
        db.Notifications.Add(new Notification { RecipientResidentId = item.MaSinhVien,
            Title = "Kết quả đơn ra/vào và tạm vắng", Content = approve ? "Đơn đã được duyệt." : $"Đơn bị từ chối: {reason}" });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Review));
    }
}
