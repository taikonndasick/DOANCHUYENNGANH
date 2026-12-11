using System.ComponentModel.DataAnnotations;

namespace QuanLyKTX.Models;
public sealed class ChiTietHoaDon
{
    [Key] public int MaChiTiet { get; set; }
    public int MaHoaDon { get; set; }
    public Invoice? HoaDon { get; set; }
    public int? MaDichVu { get; set; }
    public Service? DichVu { get; set; }
    public int? MaChiSo { get; set; }
    public UtilityReading? ChiSoDienNuoc { get; set; }
    [MaxLength(150)] public string TenKhoanThu { get; set; } = string.Empty;
    public decimal SoLuong { get; set; }
    public decimal DonGia { get; set; }
    public decimal ThanhTien { get; set; }
}
