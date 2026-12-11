using System.Security.Claims;
using System.Text.RegularExpressions;

namespace QuanLyKTX.Services;

public static class AssistantIntent
{
    public static bool Has(string text, params string[] terms) => terms.Any(t => DormQuestionMatching.Matches(text, t));

    public static string Canonicalize(string question)
    {
        var text = DormQuestionMatching.Normalize(question);
        (string From, string To)[] aliases = [
            ("điện với nước", "điện nước"), ("tiền đèn", "tiền điện"), ("phòng t", "phòng của tôi"),
            ("tên tôi", "họ tên hồ sơ của tôi"), ("tôi học lớp nào", "lớp của tôi"), ("tôi thuộc khoa nào", "khoa của tôi"),
            ("tôi đang ở phòng nào", "phòng của tôi"), ("phòng mình đang ở", "phòng của tôi"),
            ("xe của tôi", "biển số xe của tôi"), ("khám bệnh", "khám chữa bệnh"),
            ("mở cổng lúc", "giờ mở cổng"), ("đóng cổng lúc", "giờ đóng cửa"),
            ("khách được đến thăm", "khách đến thăm"), ("khách có được ở qua đêm", "khách qua đêm"),
            ("yêu cầu nào đang xử lý", "trạng thái đơn của tôi"), ("hủy đơn chờ duyệt", "hủy đơn"),
            ("đã hết chỗ", "danh sách chờ hết chỗ")
        ];
        foreach (var (from, to) in aliases) text = text.Replace(DormQuestionMatching.Normalize(from), DormQuestionMatching.Normalize(to), StringComparison.Ordinal);
        return DormQuestionMatching.Normalize(text);
    }

    public static string Resolve(string question, string previous)
    {
        var text = Canonicalize(question);
        if (DormAssistantScope.IsFollowUp(question)) return previous.Replace(" chi tiet hon", "", StringComparison.Ordinal).Trim() + " chi tiet hon";
        var wasUtility = Has(previous, "điện nước", "tiền điện", "tiền nước", "chỉ số điện", "chỉ số nước", "kwh");
        if (!wasUtility) return text;
        var room = Regex.Match(text, @"\b[a-z] [0-9]{3,4}\b");
        var previousRoom = Regex.Match(previous, @"\b[a-z] [0-9]{3,4}\b").Value;
        var previousPeriod = Regex.Match(previous, @"\b(?:[0-9]{1,2} thang (?:gan nhat|tro lai|vua qua)|thang (?:nay|truoc|[0-9]{1,2})(?: (?:nam )?20[0-9]{2})?|nam 20[0-9]{2})\b").Value;
        if (AssistantUtilityPeriod.IsFollowUp(question) || Regex.IsMatch(text, @"\A\s*(?:con )?nam 20[0-9]{2}(?: thi sao)?\s*\z"))
            return Canonicalize("điện nước " + previousRoom + " " + text);
        if (Regex.IsMatch(text, @"\A\s*(?:con )?phong [a-z] [0-9]{3,4}(?: thi sao)?\s*\z"))
            return Canonicalize("điện nước " + room.Value + " " + previousPeriod);
        if (IsUtility(text) && !HasPeriod(text) && Has(text, "còn", "bao nhiêu", "nói rõ", "chi tiết"))
            return Canonicalize(text + " " + previousRoom + " " + previousPeriod);
        return text;
    }

    public static bool IsUtility(string text) => Has(text, "điện nước", "tiền điện", "tiền nước", "chỉ số điện", "chỉ số nước", "đồng hồ", "kwh");
    public static bool HasPeriod(string text) => Regex.IsMatch(text, @"\bthang\b|\bnam 20[0-9]{2}\b|\b[0-9]{1,2} 20[0-9]{2}\b");
    public static bool HowTo(string text) => Has(text, "cách", "làm sao", "thế nào", "ở đâu", "ghi chỉ số", "nhập chỉ số", "cấu hình", "duyệt", "phát hành", "hướng dẫn", "chi tiết hơn", "đổi ảnh", "tải biên lai", "in biên lai");

    public static bool Emergency(string text) => Has(text, "có khói", "mùi khét", "bốc khói", "có cháy", "đang cháy", "xảy ra cháy", "chập điện", "rò điện", "bốc cháy");
    public const string EmergencyAnswer = "Ưu tiên an toàn ngay, không chờ xử lý đơn trên web.\n" +
        "1. Ngừng sử dụng thiết bị có dấu hiệu bất thường, rời khỏi khu vực nguy hiểm và giữ lối thoát thông thoáng.\n" +
        "2. Báo ngay bảo vệ, ban quản lý hoặc lực lượng ứng cứu phù hợp; nói rõ phòng, vị trí và dấu hiệu khói/cháy/chập điện.\n" +
        "3. Không tự tháo, đấu nối hoặc sửa thiết bị; không quay lại khu vực nguy hiểm chỉ để chụp ảnh.\n" +
        "4. Khi đã an toàn, mở biểu mẫu báo hỏng bên dưới để ghi nhận sự cố. Gửi đơn không thay thế việc báo khẩn cấp trực tiếp.";

    public static string? PolicyCode(string text)
    {
        if (Has(text, "ai có tự duyệt", "trợ lý tự duyệt", "ai có thể tự", "quyền riêng tư", "phạm vi trợ lý")) return "NQ-24";
        if (Has(text, "đối tượng áp dụng", "áp dụng cho ai", "phạm vi nội quy")) return "NQ-01";
        if (Has(text, "quá hạn") && Has(text, "bao lâu", "cảnh báo", "mấy ngày", "quy định")) return "NQ-21";
        if (Has(text, "biên bản", "bàn giao") && Has(text, "tự xác nhận", "48 giờ", "bao lâu")) return "NQ-08";
        if (Has(text, "khách") && Has(text, "thăm", "qua đêm", "tiếp", "giờ")) return "NQ-14";
        if (Has(text, "giờ mở cổng", "giờ đóng cửa", "giờ đóng cổng")) return "NQ-12";
        if (Has(text, "giờ yên tĩnh", "vệ sinh", "gây ồn", "xả rác")) return "NQ-15";
        if (Has(text, "nấu ăn", "đun nấu")) return "NQ-16";
        if (Has(text, "phòng cháy", "thoát hiểm")) return "NQ-17";
        if (Has(text, "bồi thường") || Has(text, "làm hỏng tài sản")) return "NQ-18";
        if (Has(text, "đổi giá phòng", "giá phòng thay đổi", "giá niêm yết thay đổi")) return "NQ-06";
        if (Has(text, "giữ chỗ", "hết hạn giữ chỗ")) return "NQ-05";
        if (Has(text, "tự đổi giường", "tự đổi chỗ ngủ")) return "NQ-07";
        if (Has(text, "hoàn cọc", "quy định trả phòng")) return "NQ-11";
        if (Has(text, "nửa tháng", "không đủ ngày", "cách chia tiền điện nước")) return "NQ-20";
        if (Has(text, "điểm rèn luyện") && Has(text, "quy định", "tính thế nào")) return "NQ-22";
        if (Has(text, "giấy tờ") && Has(text, "đăng ký", "hồ sơ", "chuẩn bị")) return "NQ-04";
        return null;
    }

    public static string? FeatureKey(string text, string role)
    {
        if (role == "Technician") return Has(text, "đổi mật khẩu") ? "password" : Has(text, "công việc", "việc được giao", "tiến độ") ? "work" : null;
        if (Has(text, "đổi mật khẩu")) return "password";
        if (role == "Admin")
        {
            if (Has(text, "cảnh báo", "bất thường", "rò rỉ")) return "alerts";
            if (Has(text, "bảng giá", "bậc thang", "đơn giá điện", "đơn giá nước")) return "rates";
            if (Has(text, "duyệt hồ sơ", "xét duyệt hồ sơ")) return "registration";
            if (Has(text, "kỷ luật", "rèn luyện", "vi phạm", "giải trình")) return "discipline";
            if (Has(text, "duyệt") && Has(text, "tạm vắng", "ra vào", "về trễ", "ra sớm")) return "absence";
            if (Has(text, "gia hạn", "chuyển phòng", "trả phòng", "duyệt đơn")) return "forms";
            if (Has(text, "đợt đăng ký", "đợt gia hạn")) return "periods";
            if (Has(text, "doanh thu", "thống kê")) return "dashboard";
            if (Has(text, "công việc", "báo hỏng chưa xử lý", "điều phối")) return "repair";
        }
        if (Has(text, "hóa đơn", "biên lai", "thanh toán", "công nợ", "nợ phí", "tiền cọc của tôi")) return "invoices";
        if (Has(text, "biên bản", "bàn giao", "kiểm kê")) return "handover";
        if (Has(text, "internet", "wifi", "dịch vụ")) return role == "Admin" && Has(text, "yêu cầu", "đăng ký") ? "bookings" : "services";
        if (Has(text, "khám bệnh", "khám chữa bệnh", "khám sức khỏe", "đăng ký khám")) return "medical";
        if (Has(text, "bhyt", "bảo hiểm y tế")) return "insurance";
        if (Has(text, "xe của tôi", "biển số", "đăng ký xe", "gửi xe", "phương tiện")) return "vehicle";
        if (Has(text, "đổi ảnh", "ảnh thẻ", "hồ sơ của tôi", "tên tôi", "họ tên", "mssv", "mã số sinh viên", "lớp của tôi", "khoa của tôi", "năm mấy", "năm học")) return "profile";
        if (Has(text, "hủy đơn", "đơn đã gửi", "đơn của tôi", "trạng thái đơn", "tiến độ yêu cầu")) return "forms";
        if (role == "User" && Has(text, "biểu mẫu", "mẫu đơn")) return "templates";
        if (role == "User" && Has(text, "hết chỗ", "danh sách chờ")) return "residence";
        return null;
    }
}
