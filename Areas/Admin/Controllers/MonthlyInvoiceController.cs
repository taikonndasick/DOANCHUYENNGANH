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
        var issued = 0;
        var legacy = 0;
        var pendingCheckout = 0;
        var checkoutRequests = db.StudentRequestForms.Where(x => x.FormType == "Trả phòng" &&
            (x.Status == "Chờ duyệt" || x.Status == "Pending"));
        var handoverContracts = (await db.RoomHandovers.Where(x => x.Kind == "CheckOut" && x.ConfirmedAt != null &&
                x.ResidenceHistory!.MovedOutAt == null && checkoutRequests.Any(f =>
                    f.ResidentProfileId == x.ResidenceHistory.ResidenceContract!.ResidentProfileId))
            .Select(x => x.ResidenceHistory!.ResidenceContractId).Distinct().ToListAsync()).ToHashSet();
        foreach (var contract in contracts)
        {
            if (handoverContracts.Contains(contract.Id))
            {
                pendingCheckout++;
                continue;
            }
            if (await MonthlyBilling.LegacyRentInvoices(db.Invoices, contract).AnyAsync())
            {
                legacy++;
                continue;
            }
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
        TempData["Result"] = $"Đã phát hành {issued} hóa đơn. Có {legacy} hợp đồng có hóa đơn trọn kỳ cũ cần đối soát và {pendingCheckout} hợp đồng có biên bản trả phòng xử lý tại đơn trả phòng.";
        return RedirectToAction(nameof(Index));
    }
}
