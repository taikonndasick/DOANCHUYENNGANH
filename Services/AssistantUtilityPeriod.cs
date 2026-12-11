using System.Text.RegularExpressions;

namespace QuanLyKTX.Services;

public sealed record AssistantUtilityPeriod(DateOnly From, DateOnly Until, string Label)
{
    public IReadOnlyList<DateOnly> Selected { get; init; } = [];
    public static AssistantUtilityPeriod Parse(string text, DateOnly today)
    {
        var current = new DateOnly(today.Year, today.Month, 1);
        var range = Regex.Match(text, @"\b([0-9]{1,2}) thang (?:gan nhat|tro lai|vua qua)\b");
        if (range.Success)
        {
            var count = int.Parse(range.Groups[1].Value);
            if (count is < 1 or > 12) throw new ArgumentException("Bạn chọn từ 1 đến 12 tháng gần nhất để mình tra cứu nhé.");
            return new(current.AddMonths(1 - count), current.AddMonths(1), $"{count} tháng gần nhất, gồm tháng hiện tại");
        }
        if (DormQuestionMatching.Matches(text, "tháng trước") && !DormQuestionMatching.Matches(text, "tháng này")) current = current.AddMonths(-1);
        var explicitMonths = Regex.Matches(text, @"\bthang ([0-9]{1,2})(?: (?:nam )?(20[0-9]{2}))?\b");
        if (explicitMonths.Count > 1)
        {
            var sharedYear = explicitMonths.LastOrDefault(m => m.Groups[2].Success)?.Groups[2].Value;
            var periods = explicitMonths.Select(m => {
                var value = int.Parse(m.Groups[1].Value);
                if (value is < 1 or > 12) throw new ArgumentException("Tháng cần từ 1 đến 12.");
                return new DateOnly(m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : sharedYear != null ? int.Parse(sharedYear) : today.Year, value, 1);
            }).Distinct().Order().ToArray();
            return new(periods[0], periods[^1].AddMonths(1), string.Join(" và ", periods.Select(p => p.ToString("MM/yyyy")))) { Selected = periods };
        }
        var month = Regex.Match(text, @"\bthang ([0-9]{1,2})(?: (?:nam )?(20[0-9]{2}))?\b");
        if (!month.Success) month = Regex.Match(text, @"\b([0-9]{1,2}) (20[0-9]{2})\b");
        if (month.Success)
        {
            var m = int.Parse(month.Groups[1].Value);
            var y = month.Groups[2].Success ? int.Parse(month.Groups[2].Value) : current.Year;
            if (m is < 1 or > 12) throw new ArgumentException("Tháng cần từ 1 đến 12, ví dụ: điện nước tháng 11 năm 2026.");
            current = new DateOnly(y, m, 1);
        }
        else
        {
            var year = Regex.Match(text, @"\bnam (20[0-9]{2})\b");
            if (year.Success)
            {
                var first = new DateOnly(int.Parse(year.Groups[1].Value), 1, 1);
                return new(first, first.AddYears(1), $"năm {first.Year}");
            }
        }
        return new(current, current.AddMonths(1), $"tháng {current:MM/yyyy}");
    }

    public static bool IsFollowUp(string question) => Regex.IsMatch(DormQuestionMatching.Normalize(question),
        @"\A\s*(?:(?:con |the |vay )?thang (?:nay|truoc|[0-9]{1,2})(?: (?:nam )?20[0-9]{2})?(?: thi sao)?|[0-9]{1,2} thang (?:gan nhat|tro lai|vua qua))\s*\z");
}
