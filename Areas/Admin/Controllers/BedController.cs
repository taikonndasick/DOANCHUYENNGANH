using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;

namespace QuanLyKTX.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "Admin")]
public class BedController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index(int? roomId)
    {
        ViewBag.Unassigned = await db.ResidenceContracts.Include(x => x.ResidentProfile).Include(x => x.Apartment)
            .Where(x => x.MaGiuong == null && (x.Status == "Active" || x.Status == "Draft")).ToListAsync();
        return View(await db.Giuongs.Include(x => x.Phong).Where(x => roomId == null || x.MaPhong == roomId)
            .OrderBy(x => x.MaPhong).ThenBy(x => x.SoGiuong).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignExisting(int contractId, int bedId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var contract = await db.ResidenceContracts.SingleOrDefaultAsync(x => x.Id == contractId && x.MaGiuong == null &&
            (x.Status == "Active" || x.Status == "Draft"));
        if (contract == null) return Conflict("Hợp đồng đã phân giường hoặc không còn hiệu lực.");
        var bed = await QuanLyKTX.Services.BedAllocation.Reserve(db, contract.ApartmentId, bedId);
        if (bed == null) return Conflict("Giường không còn trống hoặc không thuộc đúng phòng của hợp đồng.");
        contract.MaGiuong = bedId;
        bed.TrangThai = contract.Status == "Active" ? "DangO" : "GiuCho";
        var history = await db.ResidenceHistories.SingleOrDefaultAsync(x => x.ResidenceContractId == contractId && x.MovedOutAt == null);
        if (history != null) history.MaGiuong = bedId;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Maintenance(int id, bool maintenance)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var bed = await db.Giuongs.FindAsync(id);
        if (bed == null) return NotFound();
        if (await db.ResidenceContracts.AnyAsync(x => x.ApartmentId == bed.MaPhong && x.MaGiuong == null &&
            (x.Status == "Active" || x.Status == "Draft")))
            return Conflict("Cần đối soát phân giường cho hợp đồng cũ trong phòng trước khi bảo trì giường.");
        if (bed.TrangThai is not ("Trong" or "BaoTri") || await db.ResidenceContracts.AnyAsync(x =>
            x.MaGiuong == id && (x.Status == "Active" || x.Status == "Draft")))
            return Conflict("Không thể bảo trì giường đang ở hoặc đang giữ chỗ.");
        bed.TrangThai = maintenance ? "BaoTri" : "Trong";
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index), new { roomId = bed.MaPhong });
    }
}
