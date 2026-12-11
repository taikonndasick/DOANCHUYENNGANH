using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;
using QuanLyKTX.Services;

namespace QuanLyKTX.Areas.Admin.Controllers;
[Area("Admin"), Authorize(Roles = "Admin")]
public class MonthlyInvoiceController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        ViewBag.Buildings = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(await db.Buildings.ToListAsync(), "Id", "Name");
        return View();
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Issue(int year, int month, int? buildingId)
    {
        if (year is < 2000 or > 9998 || month is < 1 or > 12) return BadRequest("Kỳ hóa đơn không hợp lệ.");
        var period = new DateOnly(year, month, 1);
        var end = period.AddMonths(1).AddDays(-1);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var contracts = await db.ResidenceContracts.Where(x => x.Status == "Active" && x.StartDate <= end && x.EndDate >= period &&
            (buildingId == null || x.Apartment!.BuildingId == buildingId)).ToListAsync();
        var issued = 0; var legacy = 0; var partial = 0;
        foreach (var contract in contracts)
        {
            if (MonthlyBilling.HasPartialMonth(contract, period)) { partial++; continue; }
            // A pre-upgrade invoice may cover an entire term. Never bill over it
            // automatically; its actual coverage must be reconciled first.
            if (await db.Invoices.AnyAsync(x => x.Status != "Cancelled" && x.BillingPeriod == null &&
                (x.ResidenceContractId == contract.Id || (contract.RoomRegistrationRequestId != null && x.RoomRegistrationRequestId == contract.RoomRegistrationRequestId) ||
                    (x.ResidentProfileId == contract.ResidentProfileId && x.Description != null &&
                        (x.Description.Contains("Tiền phòng") || x.Description.Contains("Phí đăng ký nhận phòng"))))))
            { legacy++; continue; }
            if (await db.Invoices.AnyAsync(x => x.ResidenceContractId == contract.Id && x.BillingPeriod == period &&
                x.InvoiceKind == "TienPhong" && x.Status != "Cancelled")) continue;
            var invoice = MonthlyBilling.Create(contract, period);
            db.Invoices.Add(invoice);
            db.Notifications.Add(new Notification { RecipientResidentId = contract.ResidentProfileId,
                Title = $"Hóa đơn tiền phòng {period:MM/yyyy}", Content = $"Hóa đơn {invoice.InvoiceCode}: {invoice.TotalAmount:N0} đồng." });
            issued++;
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["Result"] = $"Đã phát hành {issued} hóa đơn. Có {legacy} hợp đồng có hóa đơn trọn kỳ cũ cần đối soát; {partial} tháng không đủ ngày chờ chốt cách tính, chưa thu thêm.";
        return RedirectToAction(nameof(Index));
    }
}
