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
    private IQueryable<StudentRequestForm> Requests() => db.StudentRequestForms
        .Where(x => x.FormType == "RaSom" || x.FormType == "VeTre" || x.FormType == "TamVangQuaDem");

    [Authorize(Roles = "User")]
    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return View(await Requests().Where(x => x.ResidentProfile!.UserId == userId)
            .OrderByDescending(x => x.Id).ToListAsync());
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
        db.StudentRequestForms.Add(new StudentRequestForm
        {
            ResidentProfileId = resident.Id, FormType = type, Title = "Ra/vào và tạm vắng",
            AbsenceFrom = from, AbsenceUntil = until, Content = reason.Trim(), Status = "ChoDuyet"
        });
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "User")]
    public async Task<IActionResult> Cancel(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var count = await Requests().Where(x => x.Id == id &&
            x.ResidentProfile!.UserId == userId && x.Status == "ChoDuyet")
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "DaHuy"));
        if (count != 1) return Conflict("Đơn không còn ở trạng thái chờ duyệt.");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Review(bool activeOnly = false)
    {
        var now = DateTime.Now;
        return View(await Requests().Include(x => x.ResidentProfile).ThenInclude(x => x!.Apartment)
            .Where(x => !activeOnly || (x.Status == "DaDuyet" && x.AbsenceFrom <= now && x.AbsenceUntil >= now))
            .OrderByDescending(x => x.Id).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Decide(int id, bool approve, string? reason)
    {
        if (!approve && (string.IsNullOrWhiteSpace(reason) || reason.Length > 500))
            return BadRequest("Nhập lý do từ chối tối đa 500 ký tự.");
        var now = DateTime.Now;
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var item = await Requests().SingleOrDefaultAsync(x => x.Id == id && x.Status == "ChoDuyet");
        if (item == null || item.AbsenceUntil <= now) return Conflict("Đơn đã xử lý hoặc hết thời gian xin phép.");
        item.Status = approve ? "DaDuyet" : "TuChoi";
        item.ReviewedById = User.FindFirstValue(ClaimTypes.NameIdentifier);
        item.ReviewedAt = now;
        item.RejectReason = approve ? null : reason!.Trim();
        db.Notifications.Add(new Notification { RecipientResidentId = item.ResidentProfileId,
            Title = "Kết quả đơn ra/vào và tạm vắng", Content = approve ? "Đơn đã được duyệt." : $"Đơn bị từ chối: {reason}" });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Review));
    }
}
