using System.Globalization;
using System.Text;

namespace QuanLyKTX.Services;

public static class DormQuestionMatching
{
    public static string Normalize(string text)
    {
        var builder = new StringBuilder();
        foreach (var character in text.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark) continue;
            builder.Append(character == 'đ' ? 'd' : char.IsLetterOrDigit(character) ? character : ' ');
        }
        return " " + string.Join(" ", builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)) + " ";
    }

    public static bool Matches(string normalizedText, string term) =>
        normalizedText.Contains(Normalize(term), StringComparison.Ordinal);

    public static bool IsRepairInquiry(string description)
    {
        var text = Normalize(description);
        // A device name alone (e.g. "giờ đóng cửa") is not evidence of a fault.
        string[] incidents = ["báo hỏng", "sửa chữa", "chập điện", "mất điện", "rò điện",
            "rò nước", "rò rỉ nước", "mất nước", "tắc cống", "vỡ ống", "bốc khói", "có khói", "mùi khét", "có cháy", "đang cháy", "xảy ra cháy"];
        if (incidents.Any(term => Matches(text, term))) return true;
        string[] assets = ["cửa", "bàn", "ghế", "tủ", "bản lề", "ổ cắm", "đèn", "quạt",
            "dây điện", "vòi", "ống nước", "bồn cầu", "thiết bị"];
        string[] faults = ["hỏng", "bị kẹt", "bị gãy", "bị vỡ", "bị rò", "bị tắc", "không chạy",
            "không hoạt động", "không sáng", "không mở được", "không đóng được", "không lên nước"];
        return assets.Any(term => Matches(text, term)) && faults.Any(term => Matches(text, term));
    }

    public static (string Specialty, string Priority) SuggestRepair(string description)
    {
        var text = Normalize(description);
        var groups = new Dictionary<string, string[]>
        {
            ["Điện"] = ["chập điện", "ổ cắm", "mất điện", "đèn", "quạt", "dây điện"],
            ["Nước"] = ["rò nước", "vòi", "ống nước", "bồn cầu", "tắc cống", "mất nước"],
            ["Mộc"] = ["cửa", "bàn", "ghế", "tủ", "bản lề"]
        };
        var ranking = groups.Select(x => (x.Key, Score: x.Value.Count(term => Matches(text, term))))
            .OrderByDescending(x => x.Score).ToArray();
        var specialty = ranking[0].Score > ranking[1].Score ? ranking[0].Key : "Cần kiểm tra";
        var urgent = new[] { "khói", "chập điện", "rò điện", "ngập", "vỡ ống", "mùi khét" }.Any(term => Matches(text, term)) ||
            (Matches(text, "cháy") && !Matches(text, "không chạy"));
        return (specialty, urgent ? "Ưu tiên kiểm tra" : "Thông thường");
    }
}
