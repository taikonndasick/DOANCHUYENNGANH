using System.Security.Claims;

namespace QuanLyKTX.Services;

public sealed record AssistantFeature(string Key, string Role, string Title, string Path, string[] Keywords, string Help);

public static class AssistantFeatureCatalog
{
    public static IReadOnlyList<AssistantFeature> All { get; } = [
        new("utility", "User", "Xem điện nước phòng", "/User/Utility", ["điện nước", "tiền điện", "tiền nước", "chỉ số điện", "chỉ số nước", "đồng hồ", "kwh"], "Chọn tháng/năm để xem chỉ số cũ, mới, lượng dùng, bảng giá đã áp dụng và hóa đơn chung. Mở Chi tiết để đối chiếu ảnh đồng hồ nếu có. Các thành viên tự chia tiền nội bộ."),
        new("profile", "User", "Xem thông tin sinh viên", "/User/Profile", ["hồ sơ của tôi", "thông tin sinh viên", "mã sinh viên", "mã số sinh viên", "mssv", "năm mấy", "năm học", "khoa", "lớp"], "Xem họ tên, mã sinh viên, lớp, khoa và năm học. Năm học tính từ hai số đầu MSSV và tăng vào tháng 9. Đổi số điện thoại/email/địa chỉ ở Cài đặt; số điện thoại phải có 10 chữ số, bắt đầu bằng 0."),
        new("residence", "User", "Xem phòng và hợp đồng", "/User/Profile/Residence", ["phòng của tôi", "phòng đang ở", "giường của tôi", "hợp đồng", "hạn hợp đồng", "tiền phòng", "giá phòng", "bạn cùng phòng", "nhận phòng"], "Xem phòng, giường, hợp đồng và kỳ cư trú. Tiền phòng thu từng tháng theo giá đã ký. Tháng ở không đủ ngày và hoàn cọc cần đối soát thủ công; hệ thống chưa có công thức tự tính."),
        new("invoices", "User", "Xem hóa đơn và thanh toán", "/User/Invoice", ["hóa đơn", "thanh toán", "công nợ", "nợ phí", "biên lai", "đã thu", "phải trả"], "Mở hóa đơn, kiểm tra từng khoản và chọn phương thức thanh toán. Thanh toán trực tuyến hiện là mô phỏng; chỉ tự bấm xác nhận sau khi kiểm tra. Điện nước dùng một hóa đơn chung của phòng."),
        new("forms", "User", "Xem đơn và biểu mẫu", "/User/Form/Submitted", ["đơn của tôi", "đơn đã gửi", "yêu cầu của tôi", "trạng thái đơn", "tiến độ", "biểu mẫu", "phản ánh", "kiến nghị", "hủy đơn"], "Xem loại đơn, trạng thái và phản hồi tại Biểu mẫu đã điền. Chỉ hủy đơn khi còn chờ và chưa được tiếp nhận. Trợ lý chỉ mở trang, không gửi hoặc hủy đơn thay bạn."),
        new("templates", "User", "Mở danh mục biểu mẫu", "/User/Form/Templates", ["danh mục biểu mẫu", "mẫu đơn", "xem biểu mẫu"], "1. Mở Danh sách biểu mẫu.\n2. Chọn loại và mẫu phù hợp với việc cần làm.\n3. Điền thông tin, kiểm tra lại rồi tự gửi.\n4. Theo dõi kết quả tại Biểu mẫu đã điền. Các thủ tục chuyển/trả phòng, gia hạn có trang riêng và điều kiện riêng."),
        new("registration", "User", "Xem đăng ký lưu trú", "/Register/Index", ["đăng ký mới", "đăng ký ở", "hồ sơ đăng ký"], "Xem đợt đăng ký đang mở, chọn phòng và chuẩn bị thông tin/MSSV, số điện thoại, giấy tờ theo biểu mẫu. Tài khoản đã cư trú dùng chức năng gia hạn/chuyển phòng tương ứng."),
        new("services", "User", "Mở dịch vụ", "/User/Service", ["dịch vụ", "internet", "giặt", "wifi"], "Xem danh mục và giá dịch vụ, chọn đăng ký, kiểm tra rồi tự gửi. Theo dõi trạng thái đăng ký và hóa đơn liên quan tại các mục tương ứng."),
        new("vehicle", "User", "Mở đăng ký biển số xe", "/User/Vehicle", ["biển số", "đăng ký xe", "gửi xe", "phương tiện"], "Mở đăng ký xe, nhập biển số, loại xe và ảnh theo biểu mẫu. Kiểm tra rồi tự gửi; theo dõi trạng thái xét duyệt trên trang này."),
        new("medical", "User", "Mở đăng ký khám chữa bệnh", "/User/Medical", ["khám sức khỏe", "khám chữa bệnh", "đăng ký khám", "y tế"], "Chọn loại đăng ký và ngày mong muốn, điền thông tin cần thiết rồi tự gửi. Trợ lý hỗ trợ thủ tục, không chẩn đoán hoặc kê đơn."),
        new("insurance", "User", "Mở khai báo BHYT", "/User/HealthInsurance", ["bhyt", "bảo hiểm y tế"], "Nhập thông tin thẻ, nơi khám, thời hạn và tệp minh chứng theo biểu mẫu rồi tự gửi. Không nhập mã thẻ hoặc giấy tờ cá nhân vào chat."),
        new("survey", "User", "Mở khảo sát", "/User/Survey", ["khảo sát", "hài lòng", "đánh giá dịch vụ"], "Chọn mức hài lòng, ghi nhận xét rồi kiểm tra và tự gửi khảo sát."),
        new("notifications", "User", "Xem thông báo", "/User/Notification", ["thông báo", "bảng tin"], "Xem các thông báo chung và thông báo gửi riêng cho tài khoản của bạn; mở từng thông báo để đọc nội dung và tệp đính kèm."),
        new("handover", "User", "Xem biên bản bàn giao", "/User/Handover", ["bàn giao", "kiểm kê", "tài sản"], "Mở biên bản để đối chiếu tài sản và chỉ số thực tế. Với biên bản nhận phòng đang cho phép xác nhận, ghi tình trạng rồi tự xác nhận hoặc gửi phản hồi sai lệch."),
        new("discipline", "User", "Mở kỷ luật và giải trình", "/DisciplineExplanation/Index", ["kỷ luật", "điểm rèn luyện", "cộng điểm", "trừ điểm", "giải trình", "vi phạm"], "Xem các ghi nhận rèn luyện, thông báo và yêu cầu giải trình; nhập bản kiểm điểm khi biểu mẫu yêu cầu rồi tự gửi."),
        new("settings", "User", "Mở cài đặt liên hệ", "/User/Profile/Settings", ["số điện thoại", "email", "địa chỉ", "liên hệ", "cài đặt"], "Cập nhật số điện thoại 10 chữ số bắt đầu bằng 0, email và địa chỉ tại Cài đặt rồi tự lưu."),
        new("password", "User", "Mở đổi mật khẩu", "/Auth/ChangePassword", ["đổi mật khẩu"], "Nhập mật khẩu cũ, mật khẩu mới và xác nhận trực tiếp tại trang Đổi mật khẩu. Không gửi mật khẩu vào chat."),
        new("dashboard", "Admin", "Mở bảng điều khiển", "/Admin", ["thống kê", "doanh thu", "tổng quan", "tỷ lệ lấp đầy"], "Xem tổng phòng/giường, chỗ trống, doanh thu và hóa đơn chưa thanh toán. Chọn tòa nhà hoặc tháng/năm để lọc theo chức năng hiện có."),
        new("utility", "Admin", "Mở quản lý điện nước", "/Admin/Utility", ["điện nước", "chỉ số điện", "chỉ số nước", "tiền điện", "tiền nước", "đồng hồ", "kwh"], "Ghi số theo phòng/tháng, đối chiếu ảnh hai đồng hồ và kiểm tra chỉ số mới không nhỏ hơn cũ. Kiểm tra bảng tính trước khi phát hành hóa đơn; số nháp được sửa trước khi phát hành."),
        new("rates", "Admin", "Mở giá điện nước", "/Admin/Utility/Rates", ["bảng giá", "bậc thang", "đơn giá điện", "đơn giá nước"], "Nhập các mốc bậc tăng dần và giá không âm; bậc cuối dùng *. Việc đổi bảng giá không thay lại các dòng khoản thu lịch sử."),
        new("alerts", "Admin", "Mở cảnh báo thông minh", "/Admin/SmartAlert", ["cảnh báo", "rò rỉ", "bất thường"], "Xem nội dung và đề xuất xử lý, giao kiểm tra kỹ thuật hoặc gửi nhắc phí rồi đánh dấu xử lý. Cảnh báo vắng mặt chưa được triển khai; quá hạn hóa đơn từ 7 ngày mới phát cảnh báo."),
        new("invoices", "Admin", "Mở quản lý hóa đơn", "/Admin/Invoice", ["hóa đơn", "thanh toán", "công nợ", "nợ phí", "biên lai"], "Kiểm tra hóa đơn và các dòng thu, xác nhận đã thu khi đã đối soát. Có thể hủy hóa đơn chưa thanh toán theo điều kiện của chức năng."),
        new("monthly", "Admin", "Mở thu tiền phòng tháng", "/Admin/MonthlyInvoice", ["thu tiền tháng", "tiền phòng tháng", "phát hành tiền phòng"], "Chọn tháng/năm và tòa nhà rồi phát hành. Hệ thống bỏ qua kỳ đã có hóa đơn, tháng lẻ và các hóa đơn trọn kỳ cũ cần đối soát."),
        new("registration", "Admin", "Mở duyệt hồ sơ", "/Admin/RegistrationRequest", ["hồ sơ", "xét duyệt", "đăng ký mới", "duyệt hồ sơ"], "Kiểm tra thông tin và minh chứng, chọn đợt và giường phù hợp rồi tự duyệt hoặc từ chối có lý do. Theo dõi hóa đơn tháng đầu và ghi nhận ký hợp đồng."),
        new("contracts", "Admin", "Mở hợp đồng cư trú", "/Admin/ResidenceContract", ["hợp đồng", "ký hợp đồng"], "Xem hợp đồng và ghi nhận ký khi đã đủ điều kiện. Sau khi ghi nhận nhận phòng, kiểm tra biên bản bàn giao liên quan."),
        new("forms", "Admin", "Mở xử lý đơn", "/Admin/FormRequest", ["đơn", "gia hạn", "chuyển phòng", "trả phòng", "yêu cầu"], "Kiểm tra từng đơn, hợp đồng, công nợ và các điều kiện nghiệp vụ trước khi tự xác nhận xử lý. Trả phòng cần kiểm kê và đối soát công nợ."),
        new("repair", "Admin", "Mở điều phối sửa chữa", "/Admin/Repair", ["sửa chữa", "báo hỏng", "công việc", "nhân viên"], "Chọn đơn báo hỏng, chuyên môn và nhân viên để giao việc. Theo dõi tiến độ và kết quả; chỉ đóng công việc đã hoàn thành."),
        new("rooms", "Admin", "Mở quản lý phòng", "/Admin/Room", ["phòng", "giường", "sức chứa", "chỗ trống"], "Quản lý phòng/loại phòng và mở quản lý giường từ mục Phòng KTX. Không giảm sức chứa khi giường đã có hợp đồng/lịch sử liên quan."),
        new("buildings", "Admin", "Mở tòa nhà", "/Admin/Building", ["tòa nhà", "tòa ktx"], "Quản lý mã tòa, giới tính được phép và thông tin tòa nhà; các thay đổi phải kiểm tra ảnh hưởng tới phòng hiện có."),
        new("residents", "Admin", "Mở danh sách sinh viên", "/Admin/Resident", ["sinh viên", "mssv", "hồ sơ sinh viên"], "Tra cứu sinh viên theo từ khóa/tòa/trạng thái; xem hồ sơ, lớp, khoa và năm học. Thay đổi cư trú phải dùng quy trình chuyển/trả phòng."),
        new("handover", "Admin", "Mở tài sản và bàn giao", "/Admin/Handover", ["bàn giao", "tài sản", "kiểm kê"], "Quản lý tài sản phòng, ghi số nhận phòng và lập kiểm kê trả phòng. Ghi nhận bồi thường theo kết quả kiểm kê trước khi thanh lý."),
        new("absence", "Admin", "Mở duyệt ra/vào", "/Absence/Review", ["tạm vắng", "về trễ", "ra sớm", "ra vào"], "Xem đơn ra/vào và tạm vắng, kiểm tra thời gian rồi duyệt hoặc từ chối có lý do. Bộ lọc đang hiệu lực giúp tra cứu đơn được phép tại thời điểm hiện tại."),
        new("discipline", "Admin", "Mở kỷ luật", "/Admin/Discipline", ["kỷ luật", "vi phạm", "rèn luyện", "giải trình"], "Chọn hợp đồng, ngày ghi nhận, loại vi phạm/khen thưởng và minh chứng. Kiểm tra điểm và khoản thu trước khi tự lưu."),
        new("knowledge", "Admin", "Mở kho tri thức", "/DormAssistant/Knowledge", ["tri thức", "nội dung hỏi đáp", "quản lý nội quy"], "Sửa nội quy/hướng dẫn, nguồn và phiên bản; chỉ nội dung đã duyệt được dùng. Nội dung gửi Gemini còn cần được đánh dấu công khai và nằm trong danh sách cho phép."),
        new("cards", "Admin", "Mở quản lý thẻ KTX", "/Admin/ResidentCard", ["thẻ ktx", "thẻ cư trú", "thẻ nội trú"], "Tra cứu thẻ theo sinh viên, kiểm tra thông tin rồi cấp/cập nhật trạng thái theo biểu mẫu hiện có."),
        new("vehicle", "Admin", "Mở quản lý xe", "/Admin/Vehicle", ["biển số", "xe", "phương tiện"], "Tra cứu phương tiện và thông tin đăng ký; dùng mục Duyệt biển số xe để xử lý đơn chờ."),
        new("templates", "Admin", "Mở quản lý biểu mẫu", "/Admin/FormTemplate", ["biểu mẫu", "mẫu đơn"], "Quản lý tên, loại, nội dung và trạng thái biểu mẫu, kiểm tra rồi tự lưu thay đổi."),
        new("notifications", "Admin", "Mở thông báo", "/Admin/Notification", ["thông báo", "bảng tin"], "Tạo và quản lý thông báo theo biểu mẫu. Kiểm tra người nhận/nội dung trước khi tự lưu hoặc phát hành."),
        new("services", "Admin", "Mở danh mục dịch vụ", "/Admin/Service", ["dịch vụ", "internet", "wifi"], "Quản lý danh mục và giá dịch vụ; mở Yêu cầu dịch vụ để xét duyệt các lượt đăng ký."),
        new("bookings", "Admin", "Mở yêu cầu dịch vụ", "/Admin/ServiceBooking", ["yêu cầu dịch vụ", "đăng ký dịch vụ"], "Kiểm tra sinh viên và dịch vụ đăng ký, sau đó tự xác nhận xử lý theo chức năng hiện có."),
        new("payments", "Admin", "Mở lịch sử khoản thu", "/Admin/Payment", ["khoản thu", "giao dịch", "lịch sử thanh toán"], "Tra cứu giao dịch và hóa đơn liên quan; chỉ các khoản thu thành công mới được tính vào tổng đã thu."),
        new("periods", "Admin", "Mở đợt đăng ký", "/Admin/RegistrationPeriod", ["đợt đăng ký", "đợt gia hạn"], "Cấu hình thời gian mở/đóng và kỳ cư trú phù hợp. Kiểm tra mốc thời gian trước khi tự lưu."),
        new("password", "Admin", "Mở đổi mật khẩu", "/Auth/ChangePassword", ["đổi mật khẩu"], "Đổi mật khẩu trực tiếp tại trang này; không nhập mật khẩu vào chat."),
        new("password", "Technician", "Mở đổi mật khẩu", "/Auth/ChangePassword", ["đổi mật khẩu"], "Đổi mật khẩu trực tiếp tại trang này; không nhập mật khẩu vào chat."),
        new("work", "Technician", "Mở công việc được giao", "/Reception/Repair", ["công việc", "việc được giao", "sửa chữa", "tiến độ"], "Chỉ xem việc được giao cho mình, cập nhật đang xử lý, ghi kết quả rồi báo hoàn thành. Không được xem thống kê phòng, điện nước hoặc công nợ toàn KTX.")
    ];

    private static string Role(ClaimsPrincipal user) => user.IsInRole("Admin") ? "Admin" : user.IsInRole("Technician") ? "Technician" : "User";

    public static AssistantFeature? Match(string text, ClaimsPrincipal user)
    {
        var features = All.Where(f => f.Role == Role(user)).ToArray();
        var intended = AssistantIntent.FeatureKey(text, Role(user));
        if (intended != null && features.FirstOrDefault(f => f.Key == intended) is { } match) return match;
        // "hoa don cua toi" contains "don cua toi"; the billing intent must win.
        if (DormQuestionMatching.Matches(text, "hóa đơn")) return features.FirstOrDefault(f => f.Key == "invoices");
        return features.Select(f => new { Feature = f, Score = f.Keywords.Where(k => DormQuestionMatching.Matches(text, k)).Sum(k => k.Length) })
            .Where(x => x.Score > 0).OrderByDescending(x => x.Score).Select(x => x.Feature).FirstOrDefault();
    }

    public static DormWorkflowGuide? ByKey(string? key, ClaimsPrincipal user)
    {
        var feature = All.FirstOrDefault(f => "feature:" + f.Key == key && f.Role == Role(user));
        return feature == null ? null : new(feature.Key, feature.Title, feature.Path, feature.Help, "Chức năng hiện hành trên website KTX");
    }
}
