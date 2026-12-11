using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;
using QuanLyKTX.ViewModels;

namespace QuanLyKTX.Areas.User.Controllers;

[Area("User"), Authorize(Roles = "User")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public class UtilityController(ApplicationDbContext db) : Controller
{
    // Membership comes from the authenticated account, never a room/user ID in the URL.
    // Draft and cancelled bills are not published meter readings for residents.
    private IQueryable<Invoice> PublishedInvoices()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return db.Invoices.AsNoTracking().Where(i => i.UtilityReadingId != null && i.Status != "Cancelled" &&
            db.ResidentProfiles.Any(r => r.UserId == userId && userId != null &&
                (r.Status == "Đang ở" || r.Status == "Active") && r.ApartmentId == i.UtilityReading!.ApartmentId));
    }

    public async Task<IActionResult> Index(int? year, int? month)
    {
        if (!ModelState.IsValid || year is < 2000 or > 9998 || month is < 1 or > 12)
            return BadRequest("Tháng/năm tra cứu không hợp lệ.");
        var selectedYear = year ?? Services.StudentAcademicYear.Today.Year;
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var room = await db.ResidentProfiles.AsNoTracking().Where(r => r.UserId == userId && userId != null &&
            (r.Status == "Đang ở" || r.Status == "Active") && r.ApartmentId != null)
            .Select(r => r.Apartment!.ApartmentCode).SingleOrDefaultAsync();
        var query = PublishedInvoices();
        var years = await query.Select(i => i.UtilityReading!.Period.Year).Distinct().ToListAsync();
        var from = new DateOnly(selectedYear, month ?? 1, 1);
        var until = month.HasValue ? from.AddMonths(1) : from.AddYears(1);
        // Listing does not load the potentially large meter photographs.
        var invoices = await query.Where(i => i.UtilityReading!.Period >= from && i.UtilityReading.Period < until)
            .OrderByDescending(i => i.UtilityReading!.Period).Select(i => new Invoice {
                Id = i.Id, InvoiceCode = i.InvoiceCode, Status = i.Status, TotalAmount = i.TotalAmount,
                UtilityReading = new UtilityReading { Id = i.UtilityReading!.Id, Period = i.UtilityReading.Period,
                    OldElectricity = i.UtilityReading.OldElectricity, NewElectricity = i.UtilityReading.NewElectricity,
                    OldWater = i.UtilityReading.OldWater, NewWater = i.UtilityReading.NewWater }
            }).ToListAsync();
        return View(new StudentUtilityViewModel { Room = room, Year = selectedYear, Month = month,
            Years = years.Append(selectedYear).Append(Services.StudentAcademicYear.Today.Year).Distinct().OrderDescending().ToArray(),
            Invoices = invoices });
    }

    public async Task<IActionResult> Details(int id)
    {
        var result = await PublishedInvoices().Where(i => i.UtilityReadingId == id)
            .Select(i => new { HasElectricityPhoto = i.UtilityReading!.ElectricityPhoto.Length >= 3,
                HasWaterPhoto = i.UtilityReading.WaterPhoto.Length >= 3,
                Invoice = new Invoice { Id = i.Id, InvoiceCode = i.InvoiceCode, Status = i.Status,
                DueDate = i.DueDate, TotalAmount = i.TotalAmount, Description = i.Description,
                UtilityReading = new UtilityReading { Id = i.UtilityReading!.Id, Period = i.UtilityReading.Period,
                    OldElectricity = i.UtilityReading.OldElectricity, NewElectricity = i.UtilityReading.NewElectricity,
                    OldWater = i.UtilityReading.OldWater, NewWater = i.UtilityReading.NewWater,
                    Apartment = new Apartment { ApartmentCode = i.UtilityReading.Apartment!.ApartmentCode },
                    Lines = i.UtilityReading.Lines.ToList() }
            }}).SingleOrDefaultAsync();
        if (result == null) return NotFound();
        ViewBag.HasElectricityPhoto = result.HasElectricityPhoto;
        ViewBag.HasWaterPhoto = result.HasWaterPhoto;
        return View(result.Invoice);
    }

    public async Task<IActionResult> Photo(int id, bool water = false)
    {
        var photo = await PublishedInvoices().Where(i => i.UtilityReadingId == id)
            .Select(i => water ? i.UtilityReading!.WaterPhoto : i.UtilityReading!.ElectricityPhoto).SingleOrDefaultAsync();
        if (photo == null || photo.Length < 3) return NotFound();
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        if (photo.Length >= 8 && photo.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
            return File(photo, "image/png");
        return photo[0] == 255 && photo[1] == 216 && photo[2] == 255 ? File(photo, "image/jpeg") : NotFound();
    }
}
