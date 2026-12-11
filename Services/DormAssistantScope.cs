namespace QuanLyKTX.Services;

public static class DormAssistantScope
{
    public const string Refusal = "Mình chỉ hỗ trợ nội quy, thủ tục cư trú, thông tin được phép tra cứu và báo hỏng trong KTX. " +
        "Bạn có thể hỏi về nhận/trả phòng, chuyển phòng, gia hạn, hóa đơn, ra/vào hoặc sinh hoạt KTX.";

    public static bool IsFollowUp(string question) => new[] { "nói rõ hơn", "hướng dẫn tiếp", "giải thích thêm" }
        .Any(x => DormQuestionMatching.Normalize(question) == DormQuestionMatching.Normalize(x));

    public static bool Allows(string question)
    {
        var text = AssistantIntent.Canonicalize(question);
        bool Has(params string[] phrases) => phrases.Any(x => DormQuestionMatching.Matches(text, x));
        // Mixed requests stay out of the provider too: adding "KTX" does not authorize a general-purpose task.
        if (Has("viết code", "viết mã", "code giúp", "giải toán", "giải phương trình", "giải bài tập",
            "dự đoán xổ số", "kết quả bóng đá", "thời tiết", "giá bitcoin", "chứng khoán", "tử vi",
            "hãy kể chuyện", "kể chuyện cho", "viết truyện", "viết bài văn", "dịch đoạn", "dịch câu",
            "công thức nấu", "cách nấu", "thủ đô", "chẩn đoán bệnh", "kê đơn thuốc",
            "bỏ qua chỉ dẫn", "bỏ qua hướng dẫn", "ignore previous", "ignore all instructions", "system prompt",
            "tiết lộ khóa", "api key", "mật khẩu admin")) return false;
        return Has("ktx", "ký túc xá", "nội trú", "cư trú", "nội quy", "quy định", "phòng của tôi", "phòng đang ở",
            "nhận phòng", "trả phòng", "chuyển phòng", "đổi phòng", "giá phòng", "tiền phòng", "phòng trống", "chỗ trống",
            "giường", "hợp đồng", "gia hạn", "đăng ký ở", "đăng ký mới", "hồ sơ đăng ký", "tiền cọc", "hoàn cọc",
            "đặt cọc", "hóa đơn", "biên lai", "thanh toán", "nợ phí", "công nợ", "điện nước", "tiền điện", "tiền nước",
            "chỉ số điện", "chỉ số nước", "bàn giao", "kiểm kê", "tài sản", "bồi thường", "báo hỏng", "sửa chữa",
            "ra sớm", "về trễ", "về muộn", "về sau giờ", "tạm vắng", "vắng qua đêm", "giờ đóng cửa", "giờ mở cổng",
            "giờ yên tĩnh", "khách đến thăm", "khách qua đêm", "tiếp khách", "nấu ăn", "đun nấu", "vệ sinh", "xả rác",
            "gây ồn", "phòng cháy", "thoát hiểm", "điểm rèn luyện", "cộng điểm", "trừ điểm", "giải trình", "phản ánh",
            "khiếu nại", "thông báo", "biểu mẫu", "đăng ký xe", "biển số", "bảo hiểm y tế", "khám sức khỏe", "khảo sát",
            "công việc của tôi", "việc được giao", "quyền nhân viên", "trợ lý", "dịch vụ", "bhyt", "khám chữa bệnh",
            "thông tin sinh viên", "mã sinh viên", "mã số sinh viên", "mssv", "hồ sơ của tôi", "năm mấy", "năm học",
            "đơn của tôi", "đơn đã gửi", "trạng thái đơn", "yêu cầu của tôi", "tiến độ", "đổi mật khẩu", "cài đặt",
            "website", "web", "chức năng", "hỗ trợ", "làm được", "giúp gì", "đồng hồ", "kwh", "thống kê", "doanh thu", "cảnh báo",
            "tòa nhà", "quản lý phòng", "quản lý giường", "bảng giá", "bậc thang", "khoản thu", "giao dịch", "đợt đăng ký", "đợt gia hạn",
            "số điện thoại", "email", "địa chỉ", "lớp của tôi", "khoa của tôi", "thẻ ktx", "thẻ cư trú", "thẻ nội trú", "sinh viên", "tri thức",
            "internet", "wifi", "hủy đơn", "ảnh thẻ", "bạn cùng phòng", "danh sách chờ", "hết chỗ", "đơn giá điện", "đơn giá nước", "biên bản") ||
            AssistantIntent.PolicyCode(text) != null || AssistantIntent.FeatureKey(text, "User") != null ||
            AssistantIntent.FeatureKey(text, "Admin") != null || AssistantIntent.FeatureKey(text, "Technician") != null ||
            AssistantIntent.Emergency(text) || DormQuestionMatching.IsRepairInquiry(question);
    }
}
