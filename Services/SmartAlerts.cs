using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Services;
public static class SmartAlerts
{
    public static async Task RefreshOverdue(ApplicationDbContext db, CancellationToken cancellationToken)
    {
        var deadline = DateTime.Now.AddDays(-7);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var overdue = await db.Invoices.Where(x => x.Status == "Unpaid" && x.DueDate <= deadline &&
            !db.CanhBaoThongMinhs.Any(a => a.LoaiCanhBao == "NoQuaHan" && a.LoaiDoiTuong == "HoaDon" && a.MaDoiTuong == x.Id))
            .Select(x => new { x.Id, x.InvoiceCode }).ToListAsync(cancellationToken);
        foreach (var invoice in overdue)
            db.CanhBaoThongMinhs.Add(new CanhBaoThongMinh {
                LoaiCanhBao = "NoQuaHan", LoaiDoiTuong = "HoaDon", MaDoiTuong = invoice.Id,
                TieuDe = "Hóa đơn quá hạn từ 7 ngày", NoiDung = $"Hóa đơn {invoice.InvoiceCode} cần đối soát công nợ.",
                DeXuatXuLy = "Kiểm tra khoản thu và gửi thông báo nhắc thanh toán." });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
