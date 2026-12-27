using System.ComponentModel.DataAnnotations;

namespace QuanLyKTX.Models;

public sealed class Giuong
{
    [Key] public int MaGiuong { get; set; }
    public int MaPhong { get; set; }
    public bool DaXacNhanTrong { get; set; }
    public Apartment? Phong { get; set; }
    [Required, MaxLength(20)] public string SoGiuong { get; set; } = string.Empty;
    [Required, MaxLength(20)] public string TrangThai { get; set; } = "Trong";
}
