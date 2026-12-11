using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public class DisciplineController(ApplicationDbContext db) : Controller
{
    private static readonly Dictionary<string, int> Categories = new()
    {
        ["Về quá giờ"] = -5,
        ["Nấu ăn sai quy định"] = -10,
        ["Gây ồn ào"] = -5,
        ["Xả rác"] = -5,
        ["Sử dụng chất cấm"] = -30,
        ["Dọn vệ sinh"] = 5,
        ["Ban tự quản"] = 10,
        ["Hiến máu hoặc tình nguyện"] = 10
    };

    public async Task<IActionResult> Index()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var current = await db.ResidenceContracts.Where(x => x.Status == "Active" && x.EndDate >= today)
            .Include(x => x.ResidentProfile).OrderBy(x => x.ResidentProfile!.FullName).ToListAsync();
        ViewBag.Contracts = new SelectList(current.Select(x => new { x.Id, Text = x.ResidentProfile!.FullName }), "Id", "Text");
        ViewBag.Categories = Categories;
        var records = await db.DisciplineRecords.OrderByDescending(x => x.Id)
            .Select(x => new RecordRow(x.Id, x.ResidenceContract!.ResidentProfileId, x.ResidenceContract.ResidentProfile!.FullName, x.TermStart,
                x.EventDate, x.Category, x.Points, x.Note, x.Evidence != null)).ToListAsync();
        return View(records);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Add(int contractId, string? category, DateOnly date, string? note, decimal fine, IFormFile? photo, bool requiresExplanation = false)
    {
        if (!ModelState.IsValid || category == null || !Categories.TryGetValue(category, out var points) ||
            fine is < 0 or > 999999999m || (fine > 0 && points > 0) || decimal.Round(fine, 2) != fine)
            return Failure("Thông tin vi phạm/khen thưởng hoặc mức phạt không hợp lệ.");

        byte[]? evidence = null;
        string? evidenceType = null;
        if (photo != null)
        {
            if (photo.Length is < 8 or > 5 * 1024 * 1024) return Failure("Ảnh phải nhỏ hơn hoặc bằng 5 MB.");
            await using var memory = new MemoryStream((int)photo.Length);
            await photo.CopyToAsync(memory);
            evidence = memory.ToArray();
            if (evidence.Length < 8) return Failure("Tệp ảnh không hợp lệ.");
            if (evidence.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
                evidenceType = "image/png";
            else if (evidence[0] == 255 && evidence[1] == 216 && evidence[2] == 255)
                evidenceType = "image/jpeg";
            else return Failure("Chỉ chấp nhận ảnh JPEG hoặc PNG.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var contract = await db.ResidenceContracts.FindAsync(contractId);
        if (contract?.Status != "Active" || date < contract.StartDate || date > contract.EndDate ||
            date > DateOnly.FromDateTime(DateTime.Today))
            return Failure("Ngày ghi nhận phải thuộc kỳ lưu trú hiện hành.");

        var term = await db.StudentRequestForms.Where(x => x.RenewalContractId == contractId &&
                x.Status == "Đã duyệt" && x.RegistrationPeriod!.ResidenceStart <= date)
            .Select(x => (DateOnly?)x.RegistrationPeriod!.ResidenceStart).MaxAsync() ?? contract.StartDate;
        var score = 100 + await db.DisciplineRecords.Where(x => x.ResidenceContractId == contractId && x.TermStart == term)
            .SumAsync(x => x.Points);
        db.DisciplineRecords.Add(new DisciplineRecord
        {
            ResidenceContractId = contract.Id, TermStart = term, EventDate = date,
            RequiresExplanation = requiresExplanation,
            Category = category, Points = points, Note = note, Evidence = evidence,
            EvidenceType = evidenceType, RecordedBy = User.FindFirstValue(ClaimTypes.NameIdentifier)
        });

        db.Notifications.Add(new Notification { RecipientResidentId = contract.ResidentProfileId,
            Title = "Ghi nhận rèn luyện cư trú", Content = requiresExplanation
                ? $"{category}. Bạn cần nộp bản kiểm điểm trong mục Kỷ luật." : $"{category}. Điểm thay đổi: {points}." });
        if (fine > 0)
            db.Invoices.Add(new Invoice
            {
                ResidentProfileId = contract.ResidentProfileId,
                InvoiceCode = $"VP-{Guid.NewGuid():N}", TotalAmount = fine,
                Description = $"Phí vi phạm nội quy: {category}"
            });

        if (score >= 50 && score + points < 50)
            db.Notifications.Add(new Notification
            {
                RecipientResidentId = contract.ResidentProfileId, Title = "Cảnh cáo điểm rèn luyện KTX",
                Content = $"Điểm rèn luyện kỳ hiện tại là {score + points}. Vui lòng liên hệ ban quản lý."
            });

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Photo(int id)
    {
        var item = await db.DisciplineRecords.Where(x => x.Id == id)
            .Select(x => new { x.Evidence, x.EvidenceType }).SingleOrDefaultAsync();
        return item?.Evidence == null ? NotFound() : File(item.Evidence, item.EvidenceType!);
    }

    private IActionResult Failure(string error)
    {
        TempData["DisciplineError"] = error;
        return RedirectToAction(nameof(Index));
    }

    public record RecordRow(int Id, int StudentId, string Student, DateOnly TermStart, DateOnly Date, string Category,
        int Points, string? Note, bool HasEvidence);
}
