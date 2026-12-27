namespace QuanLyKTX.Services;

public sealed record DormWorkflowGuide(string Key, string Title, string Path, string Steps, string Source);

public static class DormWorkflowGuides
{
    // Destinations are reviewed GET pages. Never accept a model-generated URL or submit a form here.
    public static IReadOnlyList<DormWorkflowGuide> All { get; } = Array.AsReadOnly(new[]
    {
        new DormWorkflowGuide("checkout", "Mở yêu cầu trả phòng", "/User/Request/Checkout",
            "1. Mở biểu mẫu yêu cầu trả phòng bằng nút bên dưới.\n" +
            "2. Chọn ngày trả dự kiến, nhập lý do và tình trạng phòng hiện tại.\n" +
            "3. Kiểm tra thông tin, sau đó tự bấm Gửi yêu cầu.\n" +
            "4. Theo dõi kết quả trong mục Yêu cầu của bạn; phối hợp kiểm kê, bàn giao và đối soát khoản thu với ban quản lý.\n" +
            "Gửi yêu cầu chưa có nghĩa là đã hoàn tất trả phòng. Tiền phòng tháng lẻ được tính theo ngày. Quản lý đối soát hóa đơn đã phát hành, điện nước kỳ cuối và tiền cọc.",
            "Nội quy KTX mẫu 1.0, Điều 11 và 20; biểu mẫu trả phòng hiện hành"),
        new DormWorkflowGuide("transfer", "Mở yêu cầu chuyển phòng", "/User/Profile/Transfer",
            "1. Kiểm tra hợp đồng còn ít nhất 30 ngày, không có hóa đơn cá nhân chưa thanh toán và không có đơn chuyển phòng đang chờ.\n" +
            "2. Mở chức năng chuyển phòng, chọn phòng và giường trống phù hợp. Phòng đích phải khác phòng hiện tại, cùng loại, cùng giá và phù hợp giới tính.\n" +
            "3. Nhập lý do ít nhất 10 ký tự, kiểm tra lựa chọn rồi tự bấm gửi.\n" +
            "4. Theo dõi kết quả trong mục Biểu mẫu đã điền. Chỉ chuyển chỗ khi được duyệt và hướng dẫn; việc gửi đơn chưa giữ được giường đích.",
            "Nội quy KTX mẫu 1.0, Điều 9; chức năng chuyển phòng hiện hành"),
        new DormWorkflowGuide("renew", "Mở đăng ký gia hạn", "/User/Profile/Renew",
            "1. Kiểm tra hợp đồng còn hiệu lực và không còn hóa đơn cá nhân quá hạn chưa thanh toán.\n" +
            "2. Mở chức năng gia hạn, chọn đợt đang mở với kỳ cư trú nối tiếp phù hợp. Nếu không có đợt phù hợp, liên hệ ban quản lý.\n" +
            "3. Kiểm tra kỳ đăng ký rồi tự bấm gửi đơn.\n" +
            "4. Theo dõi kết quả tại Biểu mẫu đã điền và khoản thu liên quan. Gửi đơn chưa đồng nghĩa đã được gia hạn.",
            "Nội quy KTX mẫu 1.0, Điều 10; chức năng gia hạn hiện hành"),
        new DormWorkflowGuide("absence", "Mở đăng ký ra vào và tạm vắng", "/Absence/Index",
            "1. Cổng mở thông thường 05:00–23:00. Nếu dự kiến về sau 23:00, ra trước 05:00 hoặc vắng qua đêm, mở đăng ký ra/vào và tạm vắng.\n" +
            "2. Chọn đúng loại Ra sớm, Về trễ hoặc Tạm vắng qua đêm; nhập thời gian bắt đầu, kết thúc và lý do. Cần có hợp đồng đang hiệu lực.\n" +
            "3. Kiểm tra rồi tự bấm gửi; theo dõi kết quả. Đơn chờ duyệt chưa được xem là đã được phép.\n" +
            "4. Về sau 23:00 phải liên hệ bảo vệ để kiểm tra thông tin. Nếu khẩn cấp không thể đăng ký trước, báo ngay bảo vệ/ban quản lý và giải trình sau; bước này thực hiện trực tiếp.",
            "Nội quy KTX mẫu 1.0, Điều 12–13; biểu mẫu ra/vào hiện hành. Giờ cổng là quy định mẫu đã chốt, chưa được phần mềm kiểm tra tự động"),
        new DormWorkflowGuide("repair", "Mở biểu mẫu báo hỏng", "/User/Form/Create?type=" + Uri.EscapeDataString("Sửa chữa"),
            "1. Nếu có cháy, khói, chập điện hoặc nguy hiểm, tránh xa khu vực và báo ngay bảo vệ/ban quản lý; không chờ gửi đơn, không tự tháo sửa thiết bị.\n" +
            "2. Mở biểu mẫu báo hỏng. Chọn tài sản nếu có, nhập tiêu đề và mô tả hiện tượng; đính kèm tệp nếu cần.\n" +
            "3. Kiểm tra rồi tự bấm gửi.\n" +
            "4. Theo dõi tại Biểu mẫu đã điền; ban quản lý xem xét, phân công nhân viên và thông báo kết quả xử lý. Trợ lý không tự giao việc hoặc cam kết thời gian sửa xong.",
            "Nội quy KTX mẫu 1.0, Điều 17 và 19; biểu mẫu sửa chữa hiện hành")
    });

    public static DormWorkflowGuide? ByKey(string? key) => All.FirstOrDefault(x => x.Key == key);

    public static DormWorkflowGuide? Match(string normalizedText)
    {
        bool Has(params string[] phrases) => phrases.Any(x => DormQuestionMatching.Matches(normalizedText, x));
        if (Has("trả phòng", "chuyen ra", "rời ktx")) return ByKey("checkout");
        if (Has("chuyển phòng", "đổi phòng")) return ByKey("transfer");
        if (Has("gia hạn", "đăng ký ở tiếp")) return ByKey("renew");
        if (Has("về trễ", "về muộn", "về sau giờ", "giờ đóng cửa", "giờ mở cổng", "ra sớm", "tạm vắng", "vắng qua đêm")) return ByKey("absence");
        if (Has("hướng dẫn", "cách", "làm sao", "thế nào") && DormQuestionMatching.IsRepairInquiry(normalizedText)) return ByKey("repair");
        return null;
    }
}
