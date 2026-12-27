using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;
using QuanLyKTX.Services;
using QuanLyKTX.ViewModels;

namespace QuanLyKTX.Areas.User.Controllers;

[Area("User"), Authorize(Roles = "User"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class BankPaymentController(ApplicationDbContext db, UserManager<IdentityUser> users, SePayPayments payments) : Controller
{
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int invoiceId, CancellationToken ct)
    {
        var resident = await CurrentResident();
        if (resident == null) return Challenge();
        try
        {
            var payment = await payments.CreateSession(invoiceId, resident.Id, ct);
            return payment == null ? NotFound() : RedirectToAction(nameof(Index), new { id = payment.Id });
        }
        catch (InvalidOperationException)
        {
            TempData["Error"] = "Chưa thể mở QR: cấu hình thanh toán chưa sẵn sàng hoặc hóa đơn không còn đủ điều kiện. Vui lòng kiểm tra lại.";
            return RedirectToAction("Details", "Invoice", new { id = invoiceId });
        }
    }
    public async Task<IActionResult> Index(int id)
    {
        var payment = await OwnPayment(id);
        if (payment == null) return NotFound();
        if (!payments.Ready || payment.MoiTruong != payments.Options.Mode)
            return Conflict("Cấu hình thanh toán đã thay đổi; vui lòng mở lại hóa đơn.");
        return View(new BankCheckoutViewModel(payment, payments.Options));
    }
    public async Task<IActionResult> Status(int id)
    {
        var payment = await OwnPayment(id);
        if (payment == null) return NotFound();
        return Json(new { invoiceStatus = payment.Invoice!.Status, paymentStatus = payment.Status,
            expired = payment.Invoice.RoomRegistrationRequestId.HasValue && payment.Invoice.DueDate <= DateTime.Now });
    }
    private Task<ResidentProfile?> CurrentResident() => db.ResidentProfiles.SingleOrDefaultAsync(x => x.UserId == users.GetUserId(User));
    private async Task<Payment?> OwnPayment(int id)
    {
        var resident = await CurrentResident();
        if (resident == null) return null;
        var accessible = PaymentRules.Accessible(db, resident.Id).Select(x => x.Id);
        return await db.Payments.AsNoTracking().Include(x => x.Invoice).SingleOrDefaultAsync(x => x.Id == id &&
            x.PayerResidentProfileId == resident.Id && x.MaThanhToan != null && accessible.Contains(x.InvoiceId));
    }
}
