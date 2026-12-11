using System.ComponentModel.DataAnnotations;

namespace QuanLyKTX.Models;

public class RepairWorkOrder
{
    public int Id { get; set; }
    public int? StudentRequestFormId { get; set; }
    public StudentRequestForm? StudentRequestForm { get; set; }
    [MaxLength(450)]
    public string TechnicianId { get; set; } = string.Empty;
    [MaxLength(40)]
    public string Specialty { get; set; } = string.Empty;
    [MaxLength(40)]
    public string Status { get; set; } = "Đã giao";
    public DateTime AssignedAt { get; set; } = DateTime.Now;
    public DateTime? ClosedAt { get; set; }
    public string? WorkNote { get; set; }
    public long? CanhBaoId { get; set; }
    public CanhBaoThongMinh? CanhBao { get; set; }
    [MaxLength(200)] public string? WorkTitle { get; set; }
    public string? WorkDescription { get; set; }
}
