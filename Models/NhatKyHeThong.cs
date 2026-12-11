using System.ComponentModel.DataAnnotations;

namespace QuanLyKTX.Models;
public sealed class NhatKyHeThong
{
    [Key] public long MaNhatKy { get; set; }
    [MaxLength(450)] public string? MaTaiKhoan { get; set; }
    [MaxLength(100)] public string HanhDong { get; set; } = string.Empty;
    [MaxLength(100)] public string TenBang { get; set; } = string.Empty;
    [MaxLength(100)] public string MaBanGhi { get; set; } = string.Empty;
    public string? DuLieuCuJson { get; set; }
    public string? DuLieuMoiJson { get; set; }
    public DateTime ThoiGian { get; set; } = DateTime.UtcNow;
}
