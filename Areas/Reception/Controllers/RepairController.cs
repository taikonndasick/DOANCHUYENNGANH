using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Areas.Reception.Controllers;

[Area("Reception")]
[Authorize(Roles = "Technician")]
public class RepairController(ApplicationDbContext db) : Controller
{
    private IQueryable<RepairWorkOrder> MyWork()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return db.RepairWorkOrders.Where(x => userId != null && x.TechnicianId == userId);
    }

    public async Task<IActionResult> Index() => View(await MyWork()
        .Include(x => x.StudentRequestForm).ThenInclude(x => x!.RoomAsset).ThenInclude(x => x!.Apartment)
        .OrderByDescending(x => x.Id).ToListAsync());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Progress(int id, bool finish, string? note)
    {
        if (finish && string.IsNullOrWhiteSpace(note)) return BadRequest("Vui lòng ghi kết quả sửa chữa.");
        var status = finish ? "Hoàn thành" : "Đang xử lý";
        var current = finish ? "Đang xử lý" : "Đã giao";
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var work = await MyWork().Include(x => x.StudentRequestForm).SingleOrDefaultAsync(x => x.Id == id && x.Status == current);
        if (work == null) return Conflict("Công việc đã thay đổi hoặc không được phân công cho bạn.");
        work.Status = status;
        work.WorkNote = note?.Trim();
        if (finish)
        {
            work.ClosedAt = DateTime.Now;
            if (work.StudentRequestForm is { } request)
            {
                request.Status = "Đã xử lý";
                request.AdminNote = note!.Trim();
                db.Notifications.Add(new Notification { RecipientResidentId = request.ResidentProfileId,
                    Title = "Đã hoàn thành sửa chữa", Content = $"Yêu cầu {request.Title} đã được xử lý: {note}" });
            }
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index));
    }
}
