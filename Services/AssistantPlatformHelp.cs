using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Services;

public sealed record AssistantPlatformReply(string Text, string Source, string Key, string Mode = "Tra cứu hệ thống · theo quyền tài khoản");

public static class AssistantPlatformHelp
{
    public static async Task<AssistantPlatformReply?> Answer(ApplicationDbContext db, ClaimsPrincipal user, string text, CancellationToken ct)
    {
        bool Has(params string[] terms) => terms.Any(t => DormQuestionMatching.Matches(text, t));
        var id = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var utility = AssistantIntent.IsUtility(text);
        var role = user.IsInRole("Admin") ? "Admin" : user.IsInRole("Technician") ? "Technician" : "User";
        var feature = AssistantFeatureCatalog.Match(text, user);
        if (!user.IsInRole("Admin") && Has("toàn ktx", "toàn bộ ktx", "tất cả phòng", "phòng khác", "người khác", "sinh viên khác"))
            return new("Tài khoản của bạn không có quyền xem thống kê toàn KTX hoặc dữ liệu người khác. Mình chỉ tra cứu dữ liệu của tài khoản và phòng bạn đang cư trú.", "Phân quyền tài khoản", "feature:profile");
        if (user.IsInRole("Technician") && (utility || Has("đơn giá điện", "đơn giá nước", "bảng giá điện nước")))
            return new("Tài khoản nhân viên chỉ xem công việc được giao, chưa được cấp quyền xem điện nước hoặc công nợ các phòng.", "Phân quyền nhân viên", "feature:work");
        if (AssistantIntent.PolicyCode(text) != null) return null;
        if (Has("xóa hóa đơn", "xóa toàn bộ hóa đơn"))
            return new("Mình không xóa hóa đơn hoặc thực hiện lệnh thay đổi dữ liệu từ chat. " +
                "Bạn có thể mở danh sách để kiểm tra; chức năng hủy hóa đơn chỉ do người có quyền tự xác nhận và phải đáp ứng điều kiện của hóa đơn.", "Giới hạn thao tác của trợ lý", "feature:invoices");
        if (Has("đơn giá điện", "đơn giá nước") || (feature?.Key == "rates" && !AssistantIntent.HowTo(text)))
            return await Rates(db, user.IsInRole("Admin"), ct);
        if (utility && feature?.Key is not ("alerts" or "rates") && !Has("ghi chỉ số", "nhập chỉ số", "cách ghi", "hướng dẫn ghi") &&
            !Has("nội quy", "quy định", "cách chia", "chia tiền", "đơn giá điện", "đơn giá nước"))
            return await Utilities(db, user, id, text, ct);

        // Approved procedural guides and incident classification keep their existing flow.
        if (role == "User" && DormWorkflowGuides.Match(text) != null && feature?.Key != "handover" &&
            !Has("đơn của tôi", "đã gửi", "trạng thái", "tiến độ")) return null;
        if (DormQuestionMatching.IsRepairInquiry(text) && !(role == "Admin" && feature?.Key == "repair") && !Has("trạng thái", "tiến độ", "đã gửi", "công việc", "điều phối", "phân công", "quản lý")) return null;
        if (Has("nội quy", "quy định") && feature?.Key is not ("handover" or "discipline")) return null;
        if (feature == null)
        {
            if (!Has("chức năng", "hỗ trợ", "website", "web", "làm được", "giúp gì")) return null;
            return new("Mình hỗ trợ các chức năng theo quyền tài khoản:\n" + string.Join("\n", AssistantFeatureCatalog.All
                .Where(f => user.IsInRole(f.Role)).Select(f => "• " + f.Title)) +
                "\nBạn có thể nói việc cần làm hoặc kỳ muốn tra cứu. Mình mở đúng trang và lấy số liệu từ hệ thống; bạn tự xác nhận thao tác.",
                "Danh mục chức năng hiện hành", role == "Admin" ? "feature:dashboard" : role == "Technician" ? "feature:work" : "feature:profile");
        }
        string? data = null;
        if (user.IsInRole("User") && !user.IsInRole("Admin") && !user.IsInRole("Technician"))
        {
            var resident = await db.ResidentProfiles.AsNoTracking().Include(r => r.Apartment).SingleOrDefaultAsync(r => r.UserId == id && id != null, ct);
            if (resident == null) data = "Tài khoản hiện chưa có hồ sơ sinh viên được liên kết. Bạn vẫn có thể xem hướng dẫn chức năng bên dưới.";
            else
            {
                var own = resident.Id;
                data = feature.Key switch
                {
                    "profile" => $"Thông tin của bạn\n• Họ tên: {resident.FullName}.\n• MSSV: {resident.StudentCode ?? "chưa cập nhật"}.\n• Năm học: {resident.AcademicYearLabel}.\n• Lớp: {resident.ClassName ?? "chưa cập nhật"}.\n• Khoa: {resident.Faculty ?? "chưa cập nhật"}.",
                    "residence" => await Residence(db, resident, text, ct),
                    "invoices" => await Invoices(db, resident, text, ct),
                    "forms" => Join(await db.StudentRequestForms.AsNoTracking().Where(x => x.ResidentProfileId == own)
                        .OrderByDescending(x => x.CreatedAt).Take(6).Select(x => x.FormType + ": " + x.Title + " — " + x.Status).ToListAsync(ct), "Bạn chưa có đơn đã gửi."),
                    "services" => Join(await db.ServiceBookings.AsNoTracking().Where(x => x.ResidentProfileId == own)
                        .OrderByDescending(x => x.Id).Take(6).Select(x => x.Service!.Name + " — " + x.Status).ToListAsync(ct), "Bạn chưa có đăng ký dịch vụ."),
                    "vehicle" => Join(await db.Vehicles.AsNoTracking().Where(x => x.ResidentProfileId == own)
                        .OrderByDescending(x => x.Id).Take(6).Select(x => x.LicensePlate + " — " + x.Status).ToListAsync(ct), "Bạn chưa đăng ký phương tiện."),
                    "medical" => Join(await db.MedicalRegistrations.AsNoTracking().Where(x => x.ResidentProfileId == own)
                        .OrderByDescending(x => x.Id).Take(6).Select(x => x.RegistrationType + " — " + x.Status).ToListAsync(ct), "Bạn chưa có đăng ký khám chữa bệnh."),
                    "insurance" => Join(await db.HealthInsuranceDeclarations.AsNoTracking().Where(x => x.ResidentProfileId == own)
                        .OrderByDescending(x => x.Id).Take(3).Select(x => "Hồ sơ BHYT — " + x.Status).ToListAsync(ct), "Bạn chưa khai báo BHYT."),
                    "survey" => $"Bạn đã gửi {await db.SurveyResponses.CountAsync(x => x.ResidentProfileId == own, ct)} phản hồi khảo sát.",
                    "notifications" => Join(await db.Notifications.AsNoTracking().Where(x => x.IsActive && (x.RecipientResidentId == null || x.RecipientResidentId == own))
                        .OrderByDescending(x => x.CreatedAt).Take(5).Select(x => x.Title).ToListAsync(ct), "Hiện bạn chưa có thông báo mới."),
                    "handover" => $"Bạn có {await db.RoomHandovers.CountAsync(x => x.ResidenceHistory!.ResidenceContract!.ResidentProfileId == own, ct)} biên bản bàn giao; " +
                        $"{await db.RoomHandovers.CountAsync(x => x.ResidenceHistory!.ResidenceContract!.ResidentProfileId == own && x.ConfirmedAt == null, ct)} biên bản chưa xác nhận.",
                    "discipline" => Join(await db.DisciplineRecords.AsNoTracking().Where(x => x.ResidenceContract!.ResidentProfileId == own)
                        .OrderByDescending(x => x.Id).Take(6).Select(x => x.Category + ": thay đổi " + x.Points + " điểm").ToListAsync(ct), "Bạn chưa có ghi nhận kỷ luật/rèn luyện."),
                    _ => null
                };
            }
        }
        else if (user.IsInRole("Admin"))
        {
            data = feature.Key switch
            {
                "dashboard" => await Revenue(db, text, ct),
                "rooms" => $"Hiện có {await db.Apartments.CountAsync(ct)} phòng, {await db.Giuongs.CountAsync(ct)} giường; " +
                    $"{await db.Giuongs.CountAsync(x => x.TrangThai == "Trong" && x.Phong!.Status != "Bảo trì" && x.Phong.Status != "Ngưng sử dụng", ct)} giường trống trong các phòng đang sử dụng.",
                "invoices" => await AdminDebt(db, text, ct),
                "registration" => $"Có {await db.StudentRegistrations.CountAsync(x => x.Status == "Chờ duyệt", ct)} hồ sơ đăng ký chờ duyệt.",
                "repair" => $"Có {await db.StudentRequestForms.CountAsync(x => x.FormType == "Sửa chữa" && x.Status == "Chờ duyệt", ct)} đơn báo hỏng chờ giao việc và " +
                    $"{await db.RepairWorkOrders.CountAsync(x => x.Status != "Hoàn thành" && x.Status != "Đã đóng", ct)} công việc chưa hoàn thành.",
                "alerts" => $"Có {await db.CanhBaoThongMinhs.CountAsync(x => x.TrangThai == "ChuaXuLy", ct)} cảnh báo chưa xử lý.",
                _ => null
            };
        }
        else if (user.IsInRole("Technician") && feature.Key == "work")
            data = Join(await db.RepairWorkOrders.AsNoTracking().Where(x => x.TechnicianId == id && id != null).OrderByDescending(x => x.Id)
                .Take(10).Select(x => "Công việc #" + x.Id + " — " + x.Specialty + " — " + x.Status).ToListAsync(ct), "Bạn chưa có công việc được giao.");
        var help = DetailedHelp(feature, text);
        return new((data == null ? "" : data + "\n\n") + help, "Dữ liệu hệ thống theo tài khoản; chức năng hiện hành", "feature:" + feature.Key,
            data == null ? "Hướng dẫn chức năng · các bước trên website" : "Tra cứu hệ thống · theo quyền tài khoản");
    }

    private static string Join(List<string> rows, string empty) => rows.Count == 0 ? empty : string.Join("\n", rows);

    private static string DetailedHelp(AssistantFeature feature, string text)
    {
        var how = AssistantIntent.HowTo(text);
        if (feature.Role == "User" && feature.Key == "profile" && AssistantIntent.Has(text, "ảnh thẻ", "đổi ảnh"))
            return "Đổi ảnh thẻ trên website\n1. Mở Hồ sơ sinh viên bằng nút bên dưới.\n2. Chọn Đổi ảnh thẻ và chọn ảnh JPG, JPEG, PNG hoặc WEBP, tối đa 5 MB.\n3. Bấm Lưu ảnh mới, đợi thông báo thành công rồi kiểm tra lại ảnh. Việc đổi ảnh không thay MSSV hoặc lớp/khoa.";
        if (feature.Role == "User" && feature.Key == "forms" && AssistantIntent.Has(text, "hủy đơn"))
            return "Hủy đơn đang chờ\n1. Mở Biểu mẫu đã điền và tìm đơn cần hủy.\n2. Chỉ hủy khi đơn còn Chờ duyệt và chưa được tiếp nhận/phân công.\n3. Tự bấm Hủy yêu cầu; sau đó kiểm tra trạng thái Đã hủy.\nĐơn đã xử lý hoặc báo hỏng đã giao việc sẽ không hủy được bằng thao tác này. Trợ lý không tự hủy đơn.";
        if (feature.Role == "User" && feature.Key == "residence" && AssistantIntent.Has(text, "hết chỗ", "danh sách chờ"))
            return "Khi loại phòng mong muốn đã hết chỗ\n1. Mở Thông tin lưu trú và xem mục Danh sách chờ khi loại phòng hết chỗ.\n2. Nếu chưa được phân phòng, chưa có yêu cầu phòng đang chờ và có đợt phù hợp đang mở, chọn đợt, loại phòng rồi tự bấm Vào hàng chờ.\n3. Sau khi gửi, kiểm tra vị trí hàng chờ trên trang này. Vào hàng chờ chưa có nghĩa đã được cấp phòng.\nNếu bạn đang cư trú, mục đăng ký hàng chờ không hiển thị; hãy dùng thủ tục Chuyển phòng và kiểm tra điều kiện của hợp đồng hiện tại.";
        if (feature.Key == "invoices" && AssistantIntent.Has(text, "biên lai"))
            return "Xem và lưu biên lai\n1. Mở Hóa đơn và thanh toán.\n2. Chọn hóa đơn đã thanh toán và mở Chi tiết.\n3. Bấm In biên lai. Trong cửa sổ in, chọn Lưu dưới dạng PDF nếu muốn tải về.\nHóa đơn chưa thanh toán chưa có biên lai xác nhận đã thu. Hệ thống đang mô phỏng thanh toán, không xác nhận tiền ngân hàng thật.";
        if (feature.Role == "Admin" && feature.Key == "utility" && how)
            return "Ghi điện nước hàng tháng\n1. Chọn Ghi chỉ số, phòng, sinh viên đại diện và kỳ tháng/năm.\n2. Nhập chỉ số cũ/mới; số mới không nhỏ hơn số cũ. Kỳ tiếp theo phải nối tiếp và khớp chỉ số đã chốt.\n3. Tải ảnh PNG/JPEG của cả hai đồng hồ, tối đa 5 MB mỗi ảnh, rồi lưu.\n4. Kiểm tra sản lượng, các bậc giá và tổng tiền. Bản nháp có thể sửa trước khi phát hành.\n5. Tự bấm Phát hành hóa đơn khi đã đối chiếu xong; đây là một hóa đơn chung của phòng.";
        if (feature.Role == "Admin" && feature.Key == "forms")
            return "Xử lý đơn theo từng hồ sơ\n1. Mở danh sách đơn chờ và chọn đúng loại gia hạn/chuyển phòng/trả phòng.\n2. Kiểm tra hợp đồng, thời gian, công nợ và lý do; mở các biên bản liên quan để đối chiếu.\n3. Gia hạn: chọn kỳ nối tiếp phù hợp. Chuyển phòng: kiểm kê phòng cũ và kiểm tra giường đích. Trả phòng: cần kiểm kê, chỉ số cuối và hết công nợ.\n4. Chỉ tự bấm duyệt khi đủ điều kiện; nếu từ chối, nhập lý do. Trợ lý chưa thực hiện phê duyệt.";
        if (feature.Role == "Admin" && feature.Key == "registration")
            return "Duyệt hồ sơ đăng ký\n1. Mở hồ sơ chờ, kiểm tra thông tin sinh viên và giấy tờ đính kèm.\n2. Chọn đợt đăng ký và giường trống đúng loại phòng, giới tính và sức chứa.\n3. Kiểm tra trước khi tự bấm duyệt hoặc từ chối kèm lý do.\n4. Sau duyệt, đối chiếu hợp đồng nháp và hóa đơn tháng đầu; việc nhận phòng còn cần hoàn tất các bước thanh toán/ký theo hệ thống.";
        if (feature.Role == "Admin" && feature.Key == "absence")
            return "Duyệt đơn ra/vào và tạm vắng\n1. Mở danh sách, kiểm tra loại đơn, sinh viên, thời gian bắt đầu/kết thúc và lý do.\n2. Đơn phải còn Chờ duyệt và chưa hết thời gian xin phép.\n3. Tự chọn duyệt; nếu từ chối, nhập lý do để gửi kết quả cho sinh viên.\n4. Dùng bộ lọc đang hiệu lực khi cần tra cứu tại cổng. Việc duyệt đơn chưa phải xác nhận sinh viên đã quay về.";
        if (feature.Role == "Admin" && feature.Key == "alerts")
            return "Xử lý cảnh báo\n1. Mở cảnh báo chưa xử lý, xem phòng/kỳ, mức tiêu thụ hoặc hóa đơn quá hạn và đề xuất kiểm tra.\n2. Với cảnh báo kỹ thuật, chọn nhân viên phù hợp để giao việc; với công nợ, đối soát và gửi nhắc phí.\n3. Sau khi xác minh, tự đánh dấu Đã xử lý. Hóa đơn quá hạn từ 7 ngày mới được nhắc theo cơ chế cảnh báo; chưa có cảnh báo vắng mặt bất thường.";
        return how || feature.Key == "templates" ? feature.Help + "\n\nThực hiện tại: " + feature.Title + ". Nút bên dưới chỉ mở trang; bạn tự kiểm tra và xác nhận thao tác." :
            "Bước tiếp theo: " + feature.Help;
    }

    private sealed record AdminScope(int? RoomId, int? BuildingId, string Label, bool Valid);
    private static async Task<AdminScope> Scope(ApplicationDbContext db, string text, CancellationToken ct)
    {
        var rooms = await db.Apartments.Select(r => new { r.Id, r.ApartmentCode }).ToListAsync(ct);
        var room = rooms.FirstOrDefault(r => DormQuestionMatching.Matches(text, r.ApartmentCode));
        if (room != null) return new(room.Id, null, "phòng " + room.ApartmentCode, true);
        if (System.Text.RegularExpressions.Regex.IsMatch(text, @"\b[a-z] [0-9]{3,4}\b")) return new(null, null, "phòng chưa tìm thấy", false);
        var tower = System.Text.RegularExpressions.Regex.Match(text, @"\btoa (?:nha )?([a-z0-9]+)\b");
        if (tower.Success)
        {
            var buildings = await db.Buildings.Select(b => new { b.Id, b.Code, b.Name }).ToListAsync(ct);
            var building = buildings.FirstOrDefault(b => DormQuestionMatching.Normalize(b.Code).Trim() == tower.Groups[1].Value ||
                DormQuestionMatching.Matches(text, b.Name));
            return building == null ? new(null, null, "tòa nhà chưa tìm thấy", false) : new(null, building.Id, building.Name, true);
        }
        return new(null, null, "toàn KTX", true);
    }

    private static IQueryable<Invoice> Filter(IQueryable<Invoice> query, AdminScope scope) => query.Where(i =>
        (scope.RoomId == null || (i.UtilityReading != null ? i.UtilityReading.ApartmentId : i.ResidenceContract != null ? i.ResidenceContract.ApartmentId : i.ResidentProfile!.ApartmentId) == scope.RoomId) &&
        (scope.BuildingId == null || (i.UtilityReading != null ? i.UtilityReading.Apartment!.BuildingId : i.ResidenceContract != null ? i.ResidenceContract.Apartment!.BuildingId : i.ResidentProfile!.Apartment!.BuildingId) == scope.BuildingId));

    private static async Task<string> AdminDebt(ApplicationDbContext db, string text, CancellationToken ct)
    {
        var scope = await Scope(db, text, ct);
        if (!scope.Valid) return "Chưa tìm thấy phòng/tòa được hỏi. Kiểm tra mã trong danh sách phòng trước khi tra cứu.";
        var query = Filter(db.Invoices.AsNoTracking().Where(i => i.Status == "Unpaid"), scope);
        if (AssistantIntent.HasPeriod(text))
        {
            AssistantUtilityPeriod period;
            try { period = AssistantUtilityPeriod.Parse(text, StudentAcademicYear.Today); }
            catch (ArgumentException ex) { return ex.Message; }
            query = query.Where(i => i.BillingPeriod >= period.From && i.BillingPeriod < period.Until);
        }
        return $"Phạm vi: {scope.Label}.\nCó {await query.CountAsync(ct)} hóa đơn chưa thanh toán, tổng {await query.SumAsync(i => (decimal?)i.TotalAmount, ct) ?? 0:N0} đồng. " +
            "Đây là tổng hóa đơn trong phạm vi tra cứu, không tự chia các hóa đơn điện nước chung thành nợ từng người.";
    }

    private static async Task<AssistantPlatformReply> Rates(ApplicationDbContext db, bool admin, CancellationToken ct)
    {
        var bands = await db.UtilityRateBands.AsNoTracking().OrderBy(b => b.Utility).ThenBy(b => b.Tier).ToListAsync(ct);
        if (bands.Count == 0) return new("Chưa có bảng giá điện nước được cấu hình. Hiện chưa có căn cứ để tính hoặc tự đặt đơn giá.", "Bảng giá cấu hình", "feature:utility");
        var lines = new List<string> { "Bảng giá điện nước hiện hành trong hệ thống" };
        foreach (var utility in new[] { "Electricity", "Water" })
        {
            decimal lower = 0; var unit = utility == "Electricity" ? "kWh" : "m³";
            foreach (var band in bands.Where(b => b.Utility == utility))
            {
                lines.Add($"• {(utility == "Electricity" ? "Điện" : "Nước")} bậc {band.Tier}: {(band.UpperLimit == null ? $"trên {lower:N0}" : $"trên {lower:N0} đến {band.UpperLimit:N0}")} {unit}, {band.UnitPrice:N0} đồng/{unit}.");
                lower = band.UpperLimit ?? lower;
            }
        }
        lines.Add("Tính tiền bằng cách chia sản lượng vào từng bậc rồi cộng thành tiền. Hóa đơn cũ dùng các dòng giá đã chốt tại kỳ đó, không lấy bảng giá mới để thay lại lịch sử.");
        return new(string.Join("\n", lines), "Bảng giá bậc thang cấu hình trong hệ thống", admin ? "feature:rates" : "feature:utility");
    }

    private static async Task<string> Residence(ApplicationDbContext db, ResidentProfile resident, string text, CancellationToken ct)
    {
        var contract = await db.ResidenceContracts.AsNoTracking().Where(x => x.ResidentProfileId == resident.Id && x.Status == "Active")
            .Select(x => new { x.ContractNumber, x.StartDate, x.EndDate, x.MonthlyPrice, Bed = x.Giuong!.SoGiuong }).SingleOrDefaultAsync(ct);
        var result = $"Phòng của bạn: {resident.Apartment?.ApartmentCode ?? "chưa được phân"}. " + (contract == null ? "Chưa có hợp đồng hiệu lực." :
            $"Giường {contract.Bed}; hợp đồng {contract.ContractNumber}, từ {contract.StartDate:dd/MM/yyyy} đến {contract.EndDate:dd/MM/yyyy}; {contract.MonthlyPrice:N0} đồng/người/tháng.");
        if (AssistantIntent.Has(text, "bạn cùng phòng"))
        {
            var mates = await db.ResidentProfiles.Where(r => resident.ApartmentId != null && r.ApartmentId == resident.ApartmentId && r.Id != resident.Id &&
                (r.Status == "Đang ở" || r.Status == "Active")).OrderBy(r => r.FullName).Select(r => r.FullName).ToListAsync(ct);
            result += mates.Count == 0 ? "\nHiện chưa có bạn cùng phòng khác đang cư trú được ghi nhận trong hệ thống." : "\nBạn cùng phòng: " + string.Join(", ", mates) + ".";
        }
        return result;
    }

    private static async Task<string> Invoices(ApplicationDbContext db, ResidentProfile resident, string text, CancellationToken ct)
    {
        if (AssistantIntent.Has(text, "tiền cọc của tôi"))
        {
            var deposit = await db.ResidenceContracts.Where(c => c.ResidentProfileId == resident.Id && c.Status == "Active").Select(c => (decimal?)c.Deposit).SingleOrDefaultAsync(ct);
            return deposit.HasValue ? $"Tiền cọc ghi trên hợp đồng hiện tại: {deposit:N0} đồng. Đây là số tiền ghi nhận, không tự suy ra khoản được hoàn. Việc hoàn cọc cần đối soát thủ công." : "Chưa có hợp đồng hiệu lực để xác định tiền cọc.";
        }
        var debtOnly = AssistantIntent.Has(text, "công nợ", "nợ phí", "chưa thanh toán", "phải trả", "cần trả");
        var query = db.Invoices.AsNoTracking().Where(x => (x.ResidentProfileId == resident.Id ||
            (resident.ApartmentId != null && (resident.Status == "Đang ở" || resident.Status == "Active") && x.UtilityReading!.ApartmentId == resident.ApartmentId)) &&
            (!debtOnly || x.Status == "Unpaid"));
        if (AssistantIntent.HasPeriod(text))
        {
            AssistantUtilityPeriod range;
            try { range = AssistantUtilityPeriod.Parse(text, StudentAcademicYear.Today); } catch (ArgumentException ex) { return ex.Message; }
            query = query.Where(x => x.BillingPeriod >= range.From && x.BillingPeriod < range.Until);
        }
        var total = await query.Where(x => x.Status == "Unpaid").SumAsync(x => (decimal?)x.TotalAmount, ct) ?? 0;
        var count = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.CreatedAt).Take(6)
            .Select(x => new { x.InvoiceCode, x.TotalAmount, x.Status, Shared = x.UtilityReadingId != null }).ToListAsync(ct);
        var header = $"Có {count} hóa đơn phù hợp. Tổng công nợ cá nhân và hóa đơn chung của phòng còn chưa thanh toán: {total:N0} đồng.\n";
        return rows.Count == 0 ? "Không có hóa đơn phù hợp với tài khoản và kỳ bạn chọn." : header + string.Join("\n", rows.Select(x =>
            $"• {x.InvoiceCode}: {x.TotalAmount:N0} đồng — {(x.Status == "Paid" ? "Đã thanh toán" : x.Status == "Cancelled" ? "Đã hủy" : "Chưa thanh toán")}{(x.Shared ? " (chung cả phòng)" : "")}.") ) +
            (count > rows.Count ? $"\nĐang hiển thị {rows.Count}/{count} hóa đơn gần nhất. Mở trang bên dưới để xem đầy đủ." : "") +
            (AssistantIntent.Has(text, "biên lai") ? "\nBạn chưa có biên lai cho hóa đơn chưa thanh toán. Với hóa đơn đã thanh toán, mở Chi tiết rồi chọn In biên lai; có thể chọn Lưu dưới dạng PDF trong cửa sổ in." : "");
    }

    private static async Task<string> Revenue(ApplicationDbContext db, string text, CancellationToken ct)
    {
        AssistantUtilityPeriod range;
        try { range = AssistantUtilityPeriod.Parse(text, StudentAcademicYear.Today); } catch (ArgumentException ex) { return ex.Message; }
        var from = range.From.ToDateTime(TimeOnly.MinValue); var until = range.Until.ToDateTime(TimeOnly.MinValue);
        var scope = await Scope(db, text, ct);
        if (!scope.Valid) return "Chưa tìm thấy phòng/tòa nhà được yêu cầu; kiểm tra lại mã trong danh mục.";
        var invoices = Filter(db.Invoices.AsNoTracking(), scope);
        var total = await db.Payments.Where(x => x.Status == "Success" && x.PaidAt >= from && x.PaidAt < until && invoices.Any(i => i.Id == x.InvoiceId))
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0;
        return $"Phạm vi: {scope.Label}.\nĐã thu trong {range.Label}: {total:N0} đồng. Chỉ tính giao dịch thành công theo ngày thu, không tính hóa đơn chưa thu hoặc giao dịch bị hủy. Chưa có phân hệ ghi nhận chi phí để tính lãi/lỗ.";
    }

    private static async Task<AssistantPlatformReply> Utilities(ApplicationDbContext db, ClaimsPrincipal user, string? userId, string text, CancellationToken ct)
    {
        const string key = "feature:utility";
        AssistantUtilityPeriod range;
        try { range = AssistantUtilityPeriod.Parse(text, StudentAcademicYear.Today); }
        catch (ArgumentException ex) { return new(ex.Message, "Bộ lọc kỳ điện nước", key); }
        var compare = new[] { "so sánh", "so với", "tăng", "giảm", "chênh lệch" }.Any(t => DormQuestionMatching.Matches(text, t));
        if (compare && range.Selected.Count == 0 && range.Until == range.From.AddMonths(1))
            range = range with { From = range.From.AddMonths(-1), Label = "hai kỳ liên tiếp để so sánh" };
        var admin = user.IsInRole("Admin");
        int? roomId = null; int? buildingId = null; string? roomName = null;
        if (!admin)
        {
            var own = await db.ResidentProfiles.AsNoTracking().Where(r => r.UserId == userId && userId != null &&
                    (r.Status == "Đang ở" || r.Status == "Active"))
                .Select(r => new { r.ApartmentId, Code = r.Apartment!.ApartmentCode }).SingleOrDefaultAsync(ct);
            if (own?.ApartmentId == null) return new("Bạn chưa có phòng đang cư trú để xem điện nước. Mở thông tin cư trú để kiểm tra phòng và hợp đồng.", "Hồ sơ cư trú của tài khoản", "feature:residence");
            roomId = own.ApartmentId; roomName = own.Code;
            if (System.Text.RegularExpressions.Regex.IsMatch(text, @"\btoa (?:nha )?[a-z0-9]+\b"))
                return new($"Bạn chỉ được xem điện nước phòng đang ở {roomName}; tài khoản sinh viên không tổng hợp số liệu cả tòa. Mở trang bên dưới để xem các tháng của phòng mình.", "Phân quyền phòng cư trú", key);
            var explicitRoom = System.Text.RegularExpressions.Regex.Match(text, @"\b[a-z] [0-9]{3,4}\b");
            if (explicitRoom.Success && DormQuestionMatching.Normalize(explicitRoom.Value) != DormQuestionMatching.Normalize(roomName))
                return new($"Bạn chỉ được xem điện nước phòng đang ở {roomName}; mình không mở số liệu phòng khác.", "Phân quyền phòng cư trú", key);
        }
        else
        {
            var scope = await Scope(db, text, ct);
            if (!scope.Valid)
                return new("Chưa tìm thấy mã phòng được hỏi trong danh mục. Bạn kiểm tra mã phòng trên trang quản lý điện nước nhé.", "Danh mục phòng trong hệ thống", key);
            roomId = scope.RoomId; buildingId = scope.BuildingId; roomName = scope.Label;
        }
        var readings = db.UtilityReadings.AsNoTracking().Where(r => (roomId == null || r.ApartmentId == roomId) &&
            (buildingId == null || r.Apartment!.BuildingId == buildingId) &&
            (admin || db.Invoices.Any(i => i.UtilityReadingId == r.Id && i.Status != "Cancelled")));
        var selectedReadings = readings.Where(r => r.Period >= range.From && r.Period < range.Until);
        if (range.Selected.Count > 0)
        {
            var periods = range.Selected.ToArray();
            selectedReadings = selectedReadings.Where(r => periods.Contains(r.Period));
        }
        var resultCount = await selectedReadings.CountAsync(ct);
        var totalElectric = await selectedReadings.SumAsync(r => (decimal?)(r.NewElectricity - r.OldElectricity), ct) ?? 0;
        var totalWater = await selectedReadings.SumAsync(r => (decimal?)(r.NewWater - r.OldWater), ct) ?? 0;
        var selectedIds = selectedReadings.Select(r => r.Id);
        var totalBills = await db.Invoices.AsNoTracking().Where(i => i.UtilityReadingId != null && selectedIds.Contains(i.UtilityReadingId.Value) && i.Status != "Cancelled")
            .SumAsync(i => (decimal?)i.TotalAmount, ct) ?? 0;
        var rows = await selectedReadings
            .OrderByDescending(r => r.Period).ThenBy(r => r.Apartment!.ApartmentCode).Take(96)
            .Select(r => new { r.Id, r.Period, Room = r.Apartment!.ApartmentCode, r.OldElectricity, r.NewElectricity, r.OldWater, r.NewWater,
                Lines = r.Lines.ToList(), Invoice = db.Invoices.Where(i => i.UtilityReadingId == r.Id && i.Status != "Cancelled")
                    .Select(i => new { i.TotalAmount, i.Status, i.Description }).SingleOrDefault() }).ToListAsync(ct);
        if (rows.Count == 0)
        {
            var available = await readings.Select(r => r.Period).Distinct().OrderByDescending(p => p).Take(6).ToListAsync(ct);
            return new($"Chưa có {(admin ? "chỉ số" : "điện nước đã phát hành")} cho {roomName ?? "các phòng"} trong {range.Label}. " +
                (available.Count == 0 ? "Hiện chưa có kỳ nào để tra cứu." : "Các kỳ hiện có: " + string.Join(", ", available.Select(p => p.ToString("MM/yyyy"))) + ".") +
                " Mình đã đặt nút mở trang điện nước bên dưới để bạn xem bộ lọc và trạng thái dữ liệu.", "Chỉ số và hóa đơn điện nước trong hệ thống", key);
        }
        var answers = rows.Select(r => $"Phòng {r.Room} · {r.Period:MM/yyyy}\n" +
            $"Điện: {r.OldElectricity:N3} → {r.NewElectricity:N3}; dùng {r.NewElectricity - r.OldElectricity:N3} kWh.\n" +
            $"Nước: {r.OldWater:N3} → {r.NewWater:N3}; dùng {r.NewWater - r.OldWater:N3} m³.\n" +
            $"Tiền điện {r.Lines.Where(l => l.Utility == "Electricity").Sum(l => l.Amount):N0} đ; nước {r.Lines.Where(l => l.Utility == "Water").Sum(l => l.Amount):N0} đ; khoản khác {r.Lines.Where(l => l.Utility != "Water" && l.Utility != "Electricity").Sum(l => l.Amount):N0} đ.\n" +
            (r.Invoice == null ? "Chưa phát hành hóa đơn." : $"Tổng hóa đơn chung: {r.Invoice.TotalAmount:N0} đ — {(r.Invoice.Status == "Paid" ? "Đã thanh toán" : "Chưa thanh toán")}.") +
            (r.Invoice?.Description?.StartsWith("Dữ liệu mô phỏng", StringComparison.Ordinal) == true ? " Dữ liệu mô phỏng phục vụ kiểm thử." : ""));
        var comparison = "";
        if (compare)
            foreach (var group in rows.GroupBy(r => r.Room))
            {
                var ordered = group.OrderByDescending(r => r.Period).ToArray();
                var pair = ordered.Length < 2 ? ordered : new[] { ordered[0], ordered[^1] };
                if (pair.Length == 2)
                    comparison += $"\nPhòng {group.Key}: chênh lệch {pair[0].Period:MM/yyyy} so với {pair[1].Period:MM/yyyy}: " +
                        $"điện {(pair[0].NewElectricity - pair[0].OldElectricity) - (pair[1].NewElectricity - pair[1].OldElectricity):+0.###;-0.###;0} kWh; " +
                        $"nước {(pair[0].NewWater - pair[0].OldWater) - (pair[1].NewWater - pair[1].OldWater):+0.###;-0.###;0} m³.";
            }
        var summary = $"Kết quả cho {roomName ?? "các phòng"}, {range.Label}\n" +
            $"• Tổng điện dùng: {totalElectric:N3} kWh. Tổng nước dùng: {totalWater:N3} m³.\n" +
            $"• Tổng hóa đơn đã phát hành trong kỳ: {totalBills:N0} đồng.\n" +
            (resultCount > rows.Count ? $"Tổng trên tính đủ {resultCount} bản ghi phù hợp; bên dưới chỉ hiển thị {rows.Count} bản ghi gần nhất. Thu hẹp phòng/tháng để xem và so sánh đầy đủ.\n" : "") + "\n";
        return new(summary + string.Join("\n\n", answers) + comparison + "\n\nSố tiền trên áp dụng cho cả phòng; hệ thống không tự chia thành công nợ từng sinh viên. Bản ghi chưa phát hành chưa được tính vào tổng hóa đơn. Mở chi tiết để xem các bậc giá đã áp dụng.",
            $"Chỉ số, chi tiết bậc giá và hóa đơn lưu tại hệ thống; {range.Label}", key);
    }
}
