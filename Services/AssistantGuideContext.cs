using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;

namespace QuanLyKTX.Services;

public static class AssistantGuideContext
{
    public static async Task<string> Answer(ApplicationDbContext db, ClaimsPrincipal user, DormWorkflowGuide guide, string text, CancellationToken ct)
    {
        var account = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var resident = await db.ResidentProfiles.AsNoTracking().Where(r => r.UserId == account && account != null)
            .Select(r => new { r.Id, r.ApartmentId, Room = r.Apartment!.ApartmentCode }).SingleOrDefaultAsync(ct);
        var prefix = "";
        if (resident != null && guide.Key is "checkout" or "transfer" or "renew")
        {
            var contract = await db.ResidenceContracts.AsNoTracking().Where(c => c.ResidentProfileId == resident.Id && c.Status == "Active")
                .Select(c => new { c.EndDate, c.ContractNumber }).SingleOrDefaultAsync(ct);
            var now = DateTime.Now;
            var debt = await db.Invoices.Where(i => i.Status == "Unpaid" &&
                (guide.Key == "renew" ? i.ResidentProfileId == resident.Id && i.DueDate < now :
                    i.ResidentProfileId == resident.Id || (resident.ApartmentId != null && i.UtilityReading!.ApartmentId == resident.ApartmentId)))
                .SumAsync(i => (decimal?)i.TotalAmount, ct) ?? 0;
            prefix = "Tình trạng của bạn hiện tại\n" + (contract == null ? "• Chưa có hợp đồng đang hiệu lực.\n" :
                $"• Phòng {resident.Room}; hợp đồng {contract.ContractNumber}, kết thúc {contract.EndDate:dd/MM/yyyy}.\n") +
                $"• {(guide.Key == "renew" ? "Khoản cá nhân quá hạn còn chưa thanh toán" : "Khoản cá nhân và hóa đơn chung của phòng còn chưa thanh toán")}: {debt:N0} đồng.\n" +
                (debt > 0 ? "Bạn cần kiểm tra và hoàn tất các khoản còn nợ thuộc điều kiện thủ tục trước khi gửi/duyệt.\n\n" : "Không thấy khoản nợ thuộc điều kiện kiểm tra này; các điều kiện khác vẫn được kiểm tra tại biểu mẫu.\n\n");
        }
        var detail = AssistantIntent.Has(text, "chi tiết hơn") ?
            "\n\nGiải thích thêm\n• Nút bên dưới chỉ mở biểu mẫu, chưa gửi đơn.\n• Sau khi điền, kiểm tra ngày, lý do, phòng/giường hoặc đợt đã chọn rồi mới bấm gửi.\n• Chờ kết quả ở Biểu mẫu đã điền; chưa đổi trạng thái cư trú chỉ vì đã gửi yêu cầu. Nếu bị từ chối, đọc lý do ở kết quả để biết phần cần sửa." : "";
        return prefix + "Các bước thực hiện\n" + guide.Steps + detail;
    }
}
