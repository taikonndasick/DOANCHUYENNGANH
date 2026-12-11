using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Services;

public static class KnowledgeContent
{
    public static IQueryable<DormKnowledgeArticle> Published(ApplicationDbContext db) =>
        db.DormKnowledgeArticles.AsNoTracking().Where(x => x.Status == "DaDuyet");

    public static string? Validate(DormKnowledgeArticle input)
    {
        if (string.IsNullOrWhiteSpace(input.Code) || !Regex.IsMatch(input.Code.Trim(), "\\A[A-Za-z0-9-]{1,50}\\z"))
            return "Mã nội dung chỉ gồm chữ không dấu, số và dấu gạch ngang.";
        if (input.Category is not ("NoiQuy" or "HuongDan") || input.Status is not ("Nhap" or "DaDuyet"))
            return "Loại nội dung hoặc trạng thái không hợp lệ.";
        if (string.IsNullOrWhiteSpace(input.Version)) return "Cần nhập phiên bản nội dung.";
        if ((input.Category == "HuongDan" || !string.IsNullOrWhiteSpace(input.WorkflowKey)) &&
            DormWorkflowGuides.ByKey(input.WorkflowKey) == null) return "Chọn chức năng liên quan hợp lệ; hướng dẫn bắt buộc có chức năng.";
        if (input.PublicReviewed && input.Status != "DaDuyet") return "Chỉ đánh dấu công khai cho nội dung đã duyệt.";
        return null;
    }

    public static DormWorkflowGuide? ToGuide(DormKnowledgeArticle article)
    {
        var destination = DormWorkflowGuides.ByKey(article.WorkflowKey);
        return article.Status == "DaDuyet" && article.Category == "HuongDan" && destination != null
            ? new DormWorkflowGuide(destination.Key, destination.Title, destination.Path, article.Answer,
                $"{article.Title} · phiên bản {article.Version} · {article.SourceReference}") : null;
    }

    public const string SampleDatabase = "QuanLyKTX_Test_20261202_A7F3";
    public static bool CanImport(ApplicationDbContext db) =>
        string.Equals(db.Database.GetDbConnection().Database, SampleDatabase, StringComparison.Ordinal);

    public static List<DormKnowledgeArticle> SampleArticles()
    {
        using var stream = typeof(KnowledgeContent).Assembly.GetManifestResourceStream("QuanLyKTX.NoiQuyMau")
            ?? throw new InvalidOperationException("Thiếu tài liệu nội quy mẫu.");
        using var reader = new StreamReader(stream);
        var text = reader.ReadToEnd();
        var matches = Regex.Matches(text, @"(?m)^### Điều (\d+) (.+)\r?$");
        if (matches.Count != 24) throw new InvalidOperationException("Tài liệu phải có đủ 24 điều.");
        string[] keywords = [
            "đối tượng áp dụng,phạm vi nội quy", "quyền sinh viên,trách nhiệm sinh viên,tài khoản",
            "quyền nhân viên,trách nhiệm quản lý", "đăng ký ở,đăng ký mới,hồ sơ đăng ký",
            "giữ chỗ,hết hạn giữ chỗ", "giá phòng,tiền cọc,giá hợp đồng", "nhận phòng,giường,chỗ ở",
            "biên bản nhận phòng,48 giờ,sai lệch bàn giao", "điều kiện chuyển phòng,30 ngày",
            "điều kiện gia hạn", "quy định trả phòng,hoàn cọc", "giờ đóng cửa,giờ mở cổng,về sau giờ",
            "ra sớm,về trễ,về muộn,tạm vắng", "khách đến thăm,khách qua đêm,tiếp khách",
            "giờ yên tĩnh,vệ sinh,gây ồn,xả rác", "nấu ăn,đun nấu,thiết bị điện",
            "phòng cháy,thoát hiểm,sự cố nguy hiểm", "bồi thường,tài sản,đồ hỏng",
            "quy trình sửa chữa,báo hỏng", "tiền phòng tháng,tháng không đủ ngày,chia tiền điện nước",
            "quá hạn thanh toán,cảnh báo quá hạn,7 ngày", "điểm rèn luyện,cộng điểm,trừ điểm,50 điểm",
            "giải trình,phản ánh,khiếu nại", "trợ lý AI,ngữ cảnh,quyền riêng tư" ];
        var articles = new List<DormKnowledgeArticle>();
        foreach (Match match in matches)
        {
            var number = int.Parse(match.Groups[1].Value);
            var start = match.Index + match.Length;
            var end = Regex.Match(text[start..], @"(?m)^#{1,3} ");
            var body = (end.Success ? text.Substring(start, end.Index) : text[start..]).Trim();
            articles.Add(new DormKnowledgeArticle { Code = $"NQ-{number:00}", Category = "NoiQuy", Version = "1.0",
                Status = "DaDuyet", Title = $"Điều {number}. {match.Groups[2].Value.Trim()}",
                Keywords = $"điều {number}," + keywords[number - 1], Answer = body,
                SourceReference = $"Nội quy KTX mẫu 1.0, Điều {number}; dùng trong đồ án, không phải quy định chính thức của trường" });
        }
        foreach (var guide in DormWorkflowGuides.All)
            articles.Add(new DormKnowledgeArticle { Code = "HD-" + guide.Key.ToUpperInvariant(), Category = "HuongDan",
                Version = "1.0", Status = "DaDuyet", WorkflowKey = guide.Key, Title = guide.Title,
                Keywords = guide.Key switch { "checkout" => "trả phòng,rời ktx", "transfer" => "chuyển phòng,đổi phòng",
                    "renew" => "gia hạn,đăng ký ở tiếp", "absence" => "về trễ,về muộn,ra sớm,tạm vắng,giờ đóng cửa",
                    _ => "báo hỏng,sửa chữa" }, Answer = guide.Steps, SourceReference = guide.Source });
        return articles;
    }
}
