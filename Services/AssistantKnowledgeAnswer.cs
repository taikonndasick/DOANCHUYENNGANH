using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Services;

public static class AssistantKnowledgeAnswer
{
    // Hybrid local retrieval: explicit policy intent plus weighted lexical matching.
    // This is not vector search or training new model weights.
    public static DormKnowledgeArticle[] Rank(IEnumerable<DormKnowledgeArticle> articles, string text)
    {
        var code = AssistantIntent.PolicyCode(text);
        var stop = new HashSet<string>("toi ban minh bro la gi co khong thi nao sao mot nhung cac cua cho ve trong ktx sinh vien phong quy dinh noi quy duoc can muon xem hoi hay nay".Split(' '));
        var terms = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(t => t.Length > 1 && !stop.Contains(t)).Distinct().ToArray();
        return articles.Where(a => a.Status == "DaDuyet").Select(a => new { Article = a, Score =
            (a.Code == code && code != null ? 10000 : 0) +
            a.Keywords.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Distinct().Count(k => DormQuestionMatching.Matches(text, k)) * 20 +
            terms.Sum(t => (DormQuestionMatching.Matches(DormQuestionMatching.Normalize(a.Title), t) ? 4 : 0) +
                (DormQuestionMatching.Matches(DormQuestionMatching.Normalize(a.Keywords), t) ? 3 : 0) +
                (DormQuestionMatching.Matches(DormQuestionMatching.Normalize(a.Answer), t) ? 1 : 0)) })
            .Where(x => x.Score >= 3).OrderByDescending(x => x.Score).ThenBy(x => x.Article.Id)
            .Take(code == null ? 3 : 1).Select(x => x.Article).ToArray();
    }

    public static async Task<AssistantPlatformReply?> Policy(ApplicationDbContext db, GeminiAssistant gemini, string text, CancellationToken ct)
    {
        var code = AssistantIntent.PolicyCode(text);
        if (code == null) return null;
        var article = await KnowledgeContent.Published(db).SingleOrDefaultAsync(a => a.Category == "NoiQuy" && a.Code == code, ct);
        if (article == null) return new("Nội dung quy định về chủ đề này hiện chưa được duyệt trong kho tri thức. " +
            "Mình chưa có căn cứ để đưa ra mức phí hoặc điều kiện cụ thể. Bạn có thể mở danh mục nội quy để xem những nội dung đã công bố.", "Trạng thái công bố trong kho tri thức", "");
        var generated = await gemini.ExplainKnowledge([article], ct);
        var body = generated?.Text ?? article.Answer;
        var extra = code switch
        {
            "NQ-04" => "\n\nChuẩn bị theo biểu mẫu đăng ký hiện hành:\n1. MSSV 10 số; số điện thoại 10 số bắt đầu bằng 0 và thông tin cá nhân.\n" +
                "2. Tệp căn cước, thẻ BHYT, minh chứng trúng tuyển/nhập học hoặc thẻ sinh viên, ảnh thẻ chân dung.\n3. Chọn đợt và phòng, kiểm tra lại rồi tự gửi hồ sơ.",
            "NQ-24" => "\n\nVới yêu cầu của bạn: trợ lý không tự gửi, duyệt, xóa đơn hoặc thanh toán. Mình chỉ tra cứu, giải thích và mở đúng chức năng; bạn tự xác nhận thao tác trên trang đó.",
            "NQ-20" => "\n\nCách thực hiện trên website: mỗi phòng dùng một hóa đơn điện nước chung. Các thành viên tự thỏa thuận chia tiền nội bộ; hệ thống không tự chia thành hóa đơn riêng cho từng người. Mở Điện nước phòng, chọn tháng rồi xem Chi tiết để đối chiếu chỉ số, lượng dùng và từng khoản tiền trước khi chia.",
            _ => ""
        };
        var key = code switch { "NQ-08" or "NQ-18" => "feature:handover", "NQ-12" or "NQ-13" => "absence",
            "NQ-04" => "feature:registration", "NQ-20" => "feature:utility", "NQ-21" => "feature:invoices", "NQ-22" => "feature:discipline", _ => "" };
        return new($"{article.Title}\n\n{body}{extra}", $"{article.Title} · phiên bản {article.Version} · {article.SourceReference}" +
            (generated == null ? " · trích nội dung đã duyệt" : " · Gemini diễn giải từ nguồn đã duyệt"), key,
            generated == null ? "Nội quy đã duyệt · trả lời theo nguồn" : "Gemini · có nguồn tham chiếu");
    }
}
