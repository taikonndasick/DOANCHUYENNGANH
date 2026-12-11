using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Areas.User.Controllers;

[Area("User")]
[Authorize(Roles = "User")]
public class HandoverController(ApplicationDbContext db) : Controller
{
    private IQueryable<RoomHandover> OwnRecords(string? userId) => db.RoomHandovers.Where(x => userId != null &&
        x.ResidenceHistory!.ResidenceContract!.ResidentProfile!.UserId == userId);

    public async Task<IActionResult> Index()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return View(await OwnRecords(id).Include(x => x.ResidenceHistory).ThenInclude(x => x!.Apartment)
            .OrderByDescending(x => x.CreatedAt).ToListAsync());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(int id, string? condition)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(condition)) return BadRequest("Cần ghi tình trạng tài sản.");
        var now = DateTime.Now;
        var deadline = now.AddHours(-48);
        var updated = await OwnRecords(userId).Where(x => x.Id == id && x.Kind == "CheckIn" &&
                x.ConfirmedAt == null && x.ReadyAt > deadline)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.ConfirmedAt, now)
                .SetProperty(x => x.ConfirmedBy, userId).SetProperty(x => x.StudentCondition, condition.Trim()));
        if (updated == 0) TempData["HandoverError"] = "Biên bản không còn trong thời gian xác nhận.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Feedback(int id, string? feedback)
    {
        if (string.IsNullOrWhiteSpace(feedback) || feedback.Length > 2000)
            return BadRequest("Nhập phản hồi sai lệch tối đa 2000 ký tự.");
        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var record = await OwnRecords(uid).SingleOrDefaultAsync(x => x.Id == id && x.ConfirmedAt == null);
        if (record == null) return Conflict("Biên bản đã xác nhận hoặc không thuộc tài khoản của bạn.");
        record.DiscrepancyFeedback = feedback.Trim();
        record.ReadyAt = null;
        db.Notifications.Add(new Notification { Title = "Phản hồi sai lệch bàn giao", Content = $"Biên bản {id} cần kiểm tra lại." });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index));
    }
}
