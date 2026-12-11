using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;
using QuanLyKTX.Services;

namespace QuanLyKTX.Controllers;

[Authorize(Roles = "Admin,User,Technician")]
public class DormAssistantController(ApplicationDbContext db, GeminiAssistant gemini) : Controller
{
    public IActionResult Index() => View(AssistantConversation.Read(HttpContext.Session, User, gemini.Status));

    [Authorize(Roles = "Admin")]
    public IActionResult ConnectionStatus() => Json(new { Configured = gemini.Ready, Model = gemini.ModelName,
        LastOutcome = gemini.Connection.Outcome, CheckedAtUtc = gemini.Connection.CheckedAtUtc, HttpStatus = gemini.Connection.HttpStatus });

    public async Task<IActionResult> Rules() => View(await KnowledgeContent.Published(db)
        .Where(x => x.Category == "NoiQuy").OrderBy(x => x.Code).ToListAsync());

    [Authorize(Roles = "User")]
    public async Task<IActionResult> Guides()
    {
        var articles = await KnowledgeContent.Published(db).Where(x => x.Category == "HuongDan")
            .OrderBy(x => x.Code).ToListAsync();
        return View(articles.Select(KnowledgeContent.ToGuide).OfType<DormWorkflowGuide>().ToArray());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Reset()
    {
        AssistantConversation.Clear(HttpContext.Session);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ask(string? question)
    {
        var page = AssistantConversation.Read(HttpContext.Session, User, gemini.Status);
        if (string.IsNullOrWhiteSpace(question) || question.Length > 400)
        {
            ModelState.AddModelError("question", "Vui lòng nhập câu hỏi tối đa 400 ký tự.");
            return View(nameof(Index), page);
        }

        var text = AssistantIntent.Resolve(question, page.LastTopic);
        var inScope = DormAssistantScope.Allows(text);
        string? answer = null;
        var source = "Tra cứu trực tiếp trong hệ thống theo quyền tài khoản";
        var mode = "Nội bộ";
        string? guideKey = null;
        // Authorization happens BEFORE querying data; cloud output never grants privileges.
        if (!inScope)
        {
            answer = DormAssistantScope.Refusal;
            source = "Phạm vi hỗ trợ của trợ lý KTX";
            mode = "Ngoài phạm vi · không gọi Gemini";
        }
        else if (AssistantIntent.Emergency(text))
        {
            var specialty = DormQuestionMatching.SuggestRepair(question).Specialty;
            answer = $"Phân loại sơ bộ: {specialty}. Mức ưu tiên: Ưu tiên kiểm tra.\n\n" + AssistantIntent.EmergencyAnswer;
            source = "Nội quy KTX mẫu 1.0, Điều 17; hướng dẫn tiếp nhận sự cố nguy hiểm";
            mode = "Hướng dẫn an toàn · không chờ AI xử lý";
            guideKey = User.IsInRole("Admin") ? "feature:repair" : User.IsInRole("User") ? "repair" : "feature:work";
        }
        else if (await AssistantKnowledgeAnswer.Policy(db, gemini, text, HttpContext.RequestAborted) is { } policy)
        {
            answer = policy.Text; source = policy.Source; guideKey = policy.Key; mode = policy.Mode;
        }
        else if (await AssistantPlatformHelp.Answer(db, User, text, HttpContext.RequestAborted) is { } platform)
        {
            answer = platform.Text;
            source = platform.Source;
            guideKey = platform.Key;
            mode = platform.Mode;
        }
        else if (!User.IsInRole("Admin") && IsManagementQuery(text))
            answer = "Tài khoản của bạn không có quyền tra cứu thống kê phòng, điện nước hoặc công nợ toàn KTX.";
        else if (User.IsInRole("Admin"))
            answer = await AdminAnswer(text);
        else if (User.IsInRole("Technician"))
        {
            if (DormQuestionMatching.Matches(text, "công việc") || DormQuestionMatching.Matches(text, "việc được giao"))
            {
                var owner = User.FindFirstValue(ClaimTypes.NameIdentifier);
                var jobs = await db.RepairWorkOrders.AsNoTracking().Where(x => x.TechnicianId == owner)
                    .OrderByDescending(x => x.AssignedAt).Take(10)
                    .Select(x => new { x.Id, x.Specialty, x.Status }).ToListAsync(HttpContext.RequestAborted);
                answer = jobs.Count == 0 ? "Bạn chưa có công việc được giao." :
                    string.Join("\n", jobs.Select(x => $"Công việc #{x.Id} · {x.Specialty} · {x.Status}"));
            }
        }
        else
        {
            var intendedKey = DormWorkflowGuides.Match(text)?.Key;
            var guides = await KnowledgeContent.Published(db).Where(x => x.Category == "HuongDan").ToListAsync();
            var article = guides.Select(x => new { Article = x, Score =
                    (x.WorkflowKey == intendedKey && intendedKey != null ? 100 : 0) +
                    x.Keywords.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                        .Distinct().Count(term => DormQuestionMatching.Matches(text, term)) })
                .Where(x => x.Score > 0 && (!DormQuestionMatching.IsRepairInquiry(text) || AssistantIntent.HowTo(text)))
                .OrderByDescending(x => x.Score).ThenBy(x => x.Article.Id)
                .Select(x => x.Article).FirstOrDefault();
            if (article != null)
            {
                if (KnowledgeContent.ToGuide(article) is { } publishedGuide)
                {
                    answer = await AssistantGuideContext.Answer(db, User, publishedGuide, text, HttpContext.RequestAborted);
                    source = publishedGuide.Source;
                    mode = "Hướng dẫn đã duyệt";
                    guideKey = publishedGuide.Key;
                }
            }
            else answer = await StudentAnswer(text);
        }

        if (answer == null && DormQuestionMatching.IsRepairInquiry(text))
        {
            var (specialty, priority) = DormQuestionMatching.SuggestRepair(text);
            var suggestion = await gemini.ExplainRepair(specialty, priority, HttpContext.RequestAborted);
            answer = $"Phân loại sơ bộ: {specialty}. Mức ưu tiên: {priority}.\n" +
                "Không tự tháo hoặc sửa thiết bị. Nếu có dấu hiệu nguy hiểm, tránh xa khu vực và báo ngay ban quản lý.\n" +
                (suggestion ?? "1. Gửi đơn báo hỏng trong mục Đơn từ, nêu thiết bị và hiện tượng.\n2. Theo dõi phản hồi của ban quản lý và nhân viên được giao.") +
                "\nĐây là gợi ý tham khảo; người quản lý xác nhận chuyên môn và phân công. Trợ lý chưa tạo đơn hay giao việc.";
            source = "Bộ phân loại sự cố nội bộ; hướng dẫn tiếp nhận tham khảo";
            mode = suggestion == null ? "Nội bộ · Gemini chưa dùng được hoặc đã đạt giới hạn" : "Gemini + phân loại nội bộ";
            if (User.IsInRole("User") && !User.IsInRole("Admin") && !User.IsInRole("Technician") &&
                await KnowledgeContent.Published(db).AnyAsync(x => x.Category == "HuongDan" && x.WorkflowKey == "repair")) guideKey = "repair";
        }

        if (answer == null)
        {
            var articles = await KnowledgeContent.Published(db).Where(x => x.Category == "NoiQuy").ToListAsync(HttpContext.RequestAborted);
            var matched = AssistantKnowledgeAnswer.Rank(articles, text);
            var generated = await gemini.ExplainKnowledge(matched, HttpContext.RequestAborted);
            answer = generated?.Text ?? matched.FirstOrDefault()?.Answer ??
                "Mình chưa xác định rõ chức năng hoặc quy định bạn cần. Bạn có thể hỏi cụ thể như: điện nước tháng này, hóa đơn của tôi, trạng thái đơn đã gửi, đăng ký xe hoặc cách trả phòng. " +
                "Mình sẽ tra cứu dữ liệu theo tài khoản hoặc mở đúng trang để bạn thực hiện. Với mức phí/quy định chưa được công bố trong hệ thống, mình sẽ nói rõ dữ liệu còn thiếu, không tự đặt ra câu trả lời.";
            source = string.Join("; ", matched.Where(x => generated == null ? x == matched[0] : generated.SourceIds.Contains(x.Id))
                .Select(x => $"{x.Title}: {x.SourceReference}"));
            mode = generated == null ? "Nội bộ · không sử dụng câu trả lời Gemini" : "Gemini · có nguồn tham chiếu";
            if (User.IsInRole("User") && matched.FirstOrDefault()?.WorkflowKey is { } key && DormWorkflowGuides.ByKey(key) != null)
                guideKey = key;
        }
        // Follow-up context stores a topic only, not an arbitrary instruction for the next request.
        if (inScope) page.LastTopic = text;
        page.Turns.Add(new AssistantTurn(question.Trim(), answer, source, mode, guideKey));
        AssistantConversation.Save(HttpContext.Session, page);
        return RedirectToAction(nameof(Index));
    }

    private static bool IsManagementQuery(string text) => new[]
        { "chỗ trống", "phòng trống", "nợ phí", "công nợ", "thống kê", "doanh thu", "báo hỏng chưa xử lý" }
        .Any(term => DormQuestionMatching.Matches(text, term));

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Knowledge()
    {
        ViewBag.AllowSampleImport = KnowledgeContent.CanImport(db);
        return View(await db.DormKnowledgeArticles.OrderBy(x => x.Category).ThenBy(x => x.Code).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> ImportSample()
    {
        if (!KnowledgeContent.CanImport(db)) return BadRequest("Chỉ được nhập bộ mẫu vào database kiểm thử đã chỉ định.");
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var existingCodes = await db.DormKnowledgeArticles.Select(x => x.Code).ToListAsync();
        var existingGuides = await KnowledgeContent.Published(db).Where(x => x.Category == "HuongDan")
            .Select(x => x.WorkflowKey).ToListAsync();
        var missing = KnowledgeContent.SampleArticles().Where(x => !existingCodes.Contains(x.Code) &&
            (x.Category != "HuongDan" || !existingGuides.Contains(x.WorkflowKey))).ToArray();
        db.DormKnowledgeArticles.AddRange(missing);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["KnowledgeSuccess"] = $"Đã nhập {missing.Length} nội dung mẫu; giữ nguyên các nội dung đã có. Chưa cho phép gửi ra Gemini.";
        return RedirectToAction(nameof(Knowledge));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> SaveArticle(DormKnowledgeArticle input, string? concurrencyToken)
    {
        var validation = KnowledgeContent.Validate(input);
        if (!ModelState.IsValid || validation != null || string.IsNullOrWhiteSpace(input.Title) || string.IsNullOrWhiteSpace(input.Answer) ||
            string.IsNullOrWhiteSpace(input.SourceReference) ||
            !input.Keywords.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Any(x => !string.IsNullOrWhiteSpace(DormQuestionMatching.Normalize(x))))
        {
            TempData["KnowledgeError"] = validation ?? "Cần tiêu đề, từ khóa, nội dung, phiên bản và nguồn tham chiếu đúng giới hạn độ dài.";
            return RedirectToAction(nameof(Knowledge));
        }

        var article = input.Id == 0 ? new DormKnowledgeArticle() : await db.DormKnowledgeArticles.FindAsync(input.Id);
        if (article == null) return NotFound();
        if (input.Id != 0)
        {
            try
            {
                var original = Convert.FromBase64String(concurrencyToken ?? "");
                if (original.Length != 8) throw new FormatException();
                db.Entry(article).Property(x => x.RowVersion).OriginalValue = original;
            }
            catch (FormatException)
            {
                TempData["KnowledgeError"] = "Phiên sửa không hợp lệ. Hãy tải lại trang trước khi lưu.";
                return RedirectToAction(nameof(Knowledge));
            }
        }
        article.Code = input.Code.Trim().ToUpperInvariant();
        article.Category = input.Category;
        article.Version = input.Version.Trim();
        article.Status = input.Status;
        article.WorkflowKey = string.IsNullOrWhiteSpace(input.WorkflowKey) ? null : input.WorkflowKey;
        // Every change invalidates earlier cloud review; the current admin must explicitly review again.
        article.PublicReviewed = input.PublicReviewed && input.Status == "DaDuyet";
        article.Title = input.Title.Trim();
        article.Keywords = input.Keywords.Trim();
        article.Answer = input.Answer.Trim();
        article.SourceReference = input.SourceReference.Trim();
        if (article.Id == 0) db.DormKnowledgeArticles.Add(article);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            TempData["KnowledgeError"] = "Nội dung đã được người khác sửa. Tải lại trang để xem bản mới trước khi lưu.";
            return RedirectToAction(nameof(Knowledge));
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            TempData["KnowledgeError"] = "Trùng mã nội dung hoặc đã có hướng dẫn được duyệt cho chức năng này.";
            return RedirectToAction(nameof(Knowledge));
        }
        TempData["KnowledgeSuccess"] = "Đã lưu nội dung. Trợ lý chỉ sử dụng nội dung ở trạng thái đã duyệt.";
        return RedirectToAction(nameof(Knowledge));
    }

    private async Task<string?> StudentAnswer(string text)
    {
        var roomInquiry = DormQuestionMatching.Matches(text, "phòng của tôi") || DormQuestionMatching.Matches(text, "phòng đang ở");
        var contractInquiry = DormQuestionMatching.Matches(text, "hạn hợp đồng");
        var invoiceInquiry = DormQuestionMatching.Matches(text, "hóa đơn của tôi");
        if (!roomInquiry && !contractInquiry && !invoiceInquiry) return null;

        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (id == null) return null;
        var resident = await db.ResidentProfiles.Include(x => x.Apartment).SingleOrDefaultAsync(x => x.UserId == id);
        if (resident == null) return "Tài khoản chưa gắn với hồ sơ sinh viên.";
        var answers = new List<string>();

        if (roomInquiry) answers.Add(resident.Apartment == null ? "Bạn chưa được phân phòng." :
            $"Phòng đang được gán: {resident.Apartment.ApartmentCode}. Trạng thái: {resident.Status}.");
        if (contractInquiry)
        {
            var end = await db.ResidenceContracts.Where(x => x.ResidentProfileId == resident.Id && x.Status == "Active")
                .Select(x => (DateOnly?)x.EndDate).SingleOrDefaultAsync();
            answers.Add(end.HasValue ? $"Hợp đồng có ngày kết thúc {end:dd/MM/yyyy}." : "Chưa có hợp đồng hiệu lực.");
        }
        if (invoiceInquiry)
        {
            var debts = await db.Invoices.Where(x => x.Status == "Unpaid" && (x.ResidentProfileId == resident.Id ||
                    (resident.ApartmentId != null && (resident.Status == "Đang ở" || resident.Status == "Active") &&
                        x.UtilityReading!.ApartmentId == resident.ApartmentId)))
                .OrderBy(x => x.DueDate).Select(x => new { x.InvoiceCode, x.TotalAmount }).Take(5).ToListAsync();
            answers.Add(debts.Count == 0 ? "Bạn không có hóa đơn chưa thanh toán." : string.Join("\n", debts
                .Select(x => $"{x.InvoiceCode}: {x.TotalAmount:N0} đồng.")));
        }

        return string.Join("\n", answers);
    }

    private async Task<string?> AdminAnswer(string text)
    {
        if (DormQuestionMatching.Matches(text, "chỗ trống") || DormQuestionMatching.Matches(text, "phòng trống"))
        {
            var beds = db.Giuongs.Where(x => x.TrangThai == "Trong" && x.Phong!.Status != "Bảo trì" && x.Phong.Status != "Ngưng sử dụng");
            return $"Có {await beds.CountAsync()} giường trống trong {await beds.Select(x => x.MaPhong).Distinct().CountAsync()} phòng.";
        }

        if (DormQuestionMatching.Matches(text, "nợ phí"))
        {
            var invoices = await db.Invoices.Where(x => x.Status == "Unpaid")
                .OrderBy(x => x.DueDate).Take(10).Select(x => new { x.InvoiceCode, x.TotalAmount }).ToListAsync();
            return invoices.Count == 0 ? "Không có hóa đơn chưa thanh toán." :
                string.Join("\n", invoices.Select(x => $"{x.InvoiceCode}: {x.TotalAmount:N0} đồng."));
        }

        if (DormQuestionMatching.Matches(text, "báo hỏng chưa xử lý"))
        {
            var count = await db.StudentRequestForms.CountAsync(x => x.FormType == "Sửa chữa" &&
                (x.Status == "Chờ duyệt" || x.Status == "Đang xử lý"));
            return $"Có {count} đơn báo hỏng đang chờ giao việc hoặc đang xử lý.";
        }

        return null;
    }
}
