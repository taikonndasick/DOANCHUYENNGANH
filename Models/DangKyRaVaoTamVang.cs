using System.ComponentModel.DataAnnotations;

namespace QuanLyKTX.Models;

public sealed class DangKyRaVaoTamVang
{
    [Key] public int MaDangKy { get; set; }
    public int MaSinhVien { get; set; }
    public ResidentProfile? SinhVien { get; set; }
    [Required, MaxLength(20)] public string LoaiDangKy { get; set; } = "TamVangQuaDem";
    public DateTime ThoiGianBatDau { get; set; }
    public DateTime ThoiGianKetThuc { get; set; }
    [Required, MaxLength(1000)] public string LyDo { get; set; } = string.Empty;
    [MaxLength(20)] public string TrangThai { get; set; } = "ChoDuyet";
    [MaxLength(450)] public string? MaNguoiDuyet { get; set; }
    public DateTime? NgayDuyet { get; set; }
    [MaxLength(500)] public string? LyDoTuChoi { get; set; }
}
