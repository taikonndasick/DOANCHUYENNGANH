using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Services;

namespace QuanLyKTX.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "Admin")]
public class BedController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index(int? roomId, bool overCapacity = false)
    {
        var rooms = db.Apartments.Where(r => (roomId == null || r.Id == roomId) &&
            (!overCapacity || r.CurrentOccupancy > r.MaxOccupancy));
        ViewBag.OverCapacityFilter = overCapacity;
        ViewBag.Unassigned = await db.ResidenceContracts.Include(x => x.ResidentProfile).Include(x => x.Apartment)
            .Where(x => rooms.Any(r => r.Id == x.ApartmentId) && x.MaGiuong == null && (x.Status == "Active" || x.Status == "Draft")).ToListAsync();
        ViewBag.LegacyHolds = await BedAllocation.Unassigned(db)
            .Where(x => rooms.Any(r => r.Id == x.ApartmentId))
            .GroupBy(x => x.ApartmentId!.Value)
            .ToDictionaryAsync(g => g.Key, g => g.Count());
        return View(await db.Giuongs.Include(x => x.Phong).Where(x => rooms.Any(r => r.Id == x.MaPhong))
            .OrderBy(x => x.MaPhong).ThenBy(x => x.SoGiuong).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignExisting(int contractId, int bedId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var contract = await db.ResidenceContracts.SingleOrDefaultAsync(x => x.Id == contractId && x.MaGiuong == null &&
            (x.Status == "Active" || x.Status == "Draft"));
        if (contract == null) return Conflict("Hợp đồng đã phân giường hoặc không còn hiệu lực.");
        var bed = await BedAllocation.Reserve(db, contract.ApartmentId, bedId, contract.ResidentProfileId);
        if (bed == null) return Conflict("Giường đã được phân, không thuộc đúng phòng hoặc phòng đang vượt sức chứa.");
        contract.MaGiuong = bedId;
        bed.TrangThai = contract.Status == "Active" ? "Het" : "GiuCho";
        var history = await db.ResidenceHistories.SingleOrDefaultAsync(x => x.ResidenceContractId == contractId && x.MovedOutAt == null);
        if (history != null) history.MaGiuong = bedId;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmVacant(int id)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var bed = await db.Giuongs.Include(x => x.Phong).SingleOrDefaultAsync(x => x.MaGiuong == id);
        if (bed?.Phong == null) return NotFound();
        if (bed.TrangThai != "Trong") return Conflict("Chỉ xác nhận cho giường chưa phân.");
        if (bed.DaXacNhanTrong) return RedirectToAction(nameof(Index), new { roomId = bed.MaPhong });

        var occupants = await BedAllocation.Occupants(db).CountAsync(x => x.ApartmentId == bed.MaPhong);
        var unassigned = await BedAllocation.Unassigned(db).CountAsync(x => x.ApartmentId == bed.MaPhong);
        var unverified = await db.Giuongs.CountAsync(x => x.MaPhong == bed.MaPhong && x.TrangThai == "Trong" && !x.DaXacNhanTrong);
        if (occupants >= bed.Phong.MaxOccupancy || unverified <= unassigned ||
            bed.Phong.Status is "Bảo trì" or "Ngưng sử dụng")
            return Conflict("Phòng không còn chỗ có thể xác nhận. Hãy đối soát sĩ số trước.");

        bed.DaXacNhanTrong = true;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index), new { roomId = bed.MaPhong });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Maintenance(int id, bool maintenance)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var bed = await db.Giuongs.FindAsync(id);
        if (bed == null) return NotFound();
        if (maintenance && await BedAllocation.Unassigned(db).AnyAsync(x => x.ApartmentId == bed.MaPhong))
            return Conflict("Cần đối soát các hồ sơ đang giữ chỗ trong phòng trước khi đưa giường vào bảo trì.");
        if (bed.TrangThai is not ("Trong" or "BaoTri") || await db.ResidenceContracts.AnyAsync(x =>
            x.MaGiuong == id && (x.Status == "Active" || x.Status == "Draft")))
            return Conflict("Không thể bảo trì giường đang ở hoặc đang giữ chỗ.");
        bed.TrangThai = maintenance ? "BaoTri" : "Trong";
        if (maintenance) bed.DaXacNhanTrong = false;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index), new { roomId = bed.MaPhong });
    }
}
