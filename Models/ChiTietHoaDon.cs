using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace QuanLyKTX.Models;
public sealed class ChiTietHoaDon
{
    [Key] public int MaChiTiet { get; set; }
    public int? MaHoaDon { get; set; }
    public Invoice? HoaDon { get; set; }
    public int? MaChiSo { get; set; }
    public UtilityReading? ChiSoDienNuoc { get; set; }
    [MaxLength(150)] public string TenKhoanThu { get; set; } = string.Empty;
    public decimal SoLuong { get; set; }
    public decimal DonGia { get; set; }
    public decimal ThanhTien { get; set; }
    public int Tier { get; set; }

    [NotMapped] public string Utility => TenKhoanThu;
    [NotMapped] public decimal Quantity => SoLuong;
    [NotMapped] public decimal UnitPrice => DonGia;
    [NotMapped] public decimal Amount => ThanhTien;
}
