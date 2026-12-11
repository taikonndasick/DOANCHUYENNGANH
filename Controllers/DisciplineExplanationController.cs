using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;

namespace QuanLyKTX.Controllers;
[Authorize(Roles = "Admin,User")]
public class DisciplineExplanationController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var admin = User.IsInRole("Admin");
        return View(await db.DisciplineRecords.Include(x => x.ResidenceContract).ThenInclude(x => x!.ResidentProfile)
            .Where(x => admin || x.ResidenceContract!.ResidentProfile!.UserId == uid)
            .OrderByDescending(x => x.Id).ToListAsync());
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "User")]
    public async Task<IActionResult> Submit(int id, string? explanation)
    {
        if (string.IsNullOrWhiteSpace(explanation) || explanation.Length > 4000) return BadRequest("Nhập bản kiểm điểm tối đa 4000 ký tự.");
        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var count = await db.DisciplineRecords.Where(x => x.Id == id && x.RequiresExplanation &&
            x.ResidenceContract!.ResidentProfile!.UserId == uid && x.ExplanationSubmittedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Explanation, explanation.Trim())
                .SetProperty(x => x.ExplanationSubmittedAt, DateTime.Now));
        return count == 1 ? RedirectToAction(nameof(Index)) : Conflict("Không có yêu cầu kiểm điểm phù hợp hoặc đã nộp.");
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Review(int id, string? note)
    {
        if (string.IsNullOrWhiteSpace(note) || note.Length > 1000) return BadRequest("Nhập nhận xét tối đa 1000 ký tự.");
        var count = await db.DisciplineRecords.Where(x => x.Id == id && x.ExplanationSubmittedAt != null && x.ExplanationReviewedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ReviewNote, note.Trim()).SetProperty(x => x.ExplanationReviewedAt, DateTime.Now));
        return count == 1 ? RedirectToAction(nameof(Index)) : Conflict("Bản kiểm điểm chưa nộp hoặc đã xử lý.");
    }
}
