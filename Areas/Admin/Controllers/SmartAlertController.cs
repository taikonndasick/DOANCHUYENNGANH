using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Areas.Admin.Controllers;
[Area("Admin"), Authorize(Roles = "Admin")]
public class SmartAlertController(ApplicationDbContext db, UserManager<IdentityUser> users) : Controller
{
    public async Task<IActionResult> Index(string? status)
    {
        ViewBag.Status = status;
        ViewBag.IncreasePercent = await db.UtilityAlertPolicies.AsNoTracking().Where(x => x.Id == 1)
            .Select(x => x.IncreasePercent).SingleOrDefaultAsync();
        ViewBag.Technicians = await users.GetUsersInRoleAsync("Technician");
        return View(await db.CanhBaoThongMinhs.Where(x => status == null || x.TrangThai == status)
            .OrderByDescending(x => x.MaCanhBao).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Assign(long id, string? technicianId)
    {
        var technician = technicianId == null ? null : await users.FindByIdAsync(technicianId);
        if (technician == null || !await users.IsInRoleAsync(technician, "Technician")) return BadRequest("Chọn nhân viên kỹ thuật hợp lệ.");
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var alert = await db.CanhBaoThongMinhs.SingleOrDefaultAsync(x => x.MaCanhBao == id && x.TrangThai == "ChuaXuLy");
        if (alert == null || alert.LoaiDoiTuong != "ChiSoDienNuoc" || await db.RepairWorkOrders.AnyAsync(x => x.CanhBaoId == id))
            return Conflict("Cảnh báo đã phân công, đã xử lý hoặc không phải cảnh báo kỹ thuật.");
        db.RepairWorkOrders.Add(new RepairWorkOrder { CanhBaoId = id, TechnicianId = technician.Id,
            Specialty = alert.LoaiCanhBao == "Water" ? "Nước" : "Điện", WorkTitle = alert.TieuDe,
            WorkDescription = $"{alert.NoiDung}\n{alert.DeXuatXuLy}" });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Resolve(long id)
    {
        var count = await db.CanhBaoThongMinhs.Where(x => x.MaCanhBao == id && x.TrangThai == "ChuaXuLy")
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.TrangThai, "DaXuLy"));
        return count == 1 ? RedirectToAction(nameof(Index)) : Conflict("Cảnh báo đã xử lý hoặc không tồn tại.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Remind(long id)
    {
        var alert = await db.CanhBaoThongMinhs.FindAsync(id);
        if (alert == null) return NotFound();
        if (alert.LoaiDoiTuong != "HoaDon") return BadRequest("Cảnh báo này cần kiểm tra kỹ thuật.");
        var invoice = await db.Invoices.FindAsync(alert.MaDoiTuong);
        if (invoice == null || invoice.Status != "Unpaid") return Conflict("Hóa đơn đã thanh toán hoặc không tồn tại.");
        db.Notifications.Add(new Notification { RecipientResidentId = invoice.ResidentProfileId,
            Title = "Nhắc thanh toán hóa đơn quá hạn", Content = $"Hóa đơn {invoice.InvoiceCode} còn {invoice.TotalAmount:N0} đồng chưa thanh toán." });
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}
