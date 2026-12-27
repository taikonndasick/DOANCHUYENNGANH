using System.ComponentModel.DataAnnotations;

namespace QuanLyKTX.Models;
public sealed class CanhBaoThongMinh
{
    [Key] public long MaCanhBao { get; set; }
    [MaxLength(50)] public string LoaiCanhBao { get; set; } = string.Empty;
    [MaxLength(50)] public string LoaiDoiTuong { get; set; } = string.Empty;
    public int MaDoiTuong { get; set; }
    [MaxLength(200)] public string TieuDe { get; set; } = string.Empty;
    public string NoiDung { get; set; } = string.Empty;
    [MaxLength(20)] public string MucDo { get; set; } = "CanhBao";
    public string? DeXuatXuLy { get; set; }
    [MaxLength(20)] public string TrangThai { get; set; } = "ChuaXuLy";
    public DateTime NgayPhatHien { get; set; } = DateTime.Now;
    public decimal? ChiSoKyTruoc { get; set; }
    public decimal? ChiSoKyNay { get; set; }
    public decimal? NguongTangPhanTram { get; set; }
    public bool HienThiDienNuoc { get; set; }
}
