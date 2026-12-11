using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public class RegistrationPeriodController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index() => View(await db.RegistrationPeriods
        .OrderByDescending(x => x.OpensAt).ToListAsync());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RegistrationPeriod input)
    {
        if (!ModelState.IsValid || input.Purpose is not ("Residence" or "Renewal") ||
            input.OpensAt >= input.ClosesAt || input.ResidenceStart >= input.ResidenceEnd ||
            (input.Purpose == "Renewal" && (input.RenewalFee == null ||
                input.RenewalFee is < 0 or > 999999999m || decimal.Round(input.RenewalFee.Value, 2) != input.RenewalFee)))
        {
            TempData["PeriodError"] = "Kiểm tra tên, thời gian mở/đóng, ngày bắt đầu/kết thúc ở và khoản phí gia hạn.";
            return RedirectToAction(nameof(Index));
        }

        input.Id = 0;
        if (input.Purpose == "Residence") input.RenewalFee = null;
        db.RegistrationPeriods.Add(input);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}