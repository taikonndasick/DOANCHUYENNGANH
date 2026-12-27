using System.ComponentModel.DataAnnotations;

namespace QuanLyKTX.Models;

// Store reconciliation evidence, not the full bank statement or webhook body.
public class GiaoDichDoiSoat
{
    public long Id { get; set; }
    public long MaGiaoDichSePay { get; set; }
    [MaxLength(10)] public string MoiTruong { get; set; } = "Test";
    public int? MaThanhToan { get; set; }
    public Payment? ThanhToan { get; set; }
    [MaxLength(40)] public string? NoiDungThanhToan { get; set; }
    [MaxLength(100)] public string? MaThamChieu { get; set; }
    public decimal SoTien { get; set; }
    [MaxLength(20)] public string TrangThai { get; set; } = "CanDoiSoat";
    [MaxLength(300)] public string LyDo { get; set; } = "";
    public DateTime NgayNhan { get; set; } = DateTime.Now;
}
