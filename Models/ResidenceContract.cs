using System.ComponentModel.DataAnnotations;

namespace QuanLyKTX.Models;

public class ResidenceContract
{
    public int Id { get; set; }
    [MaxLength(50)]
    public string ContractNumber { get; set; } = string.Empty;
    public int ResidentProfileId { get; set; }
    public ResidentProfile? ResidentProfile { get; set; }
    public int ApartmentId { get; set; }
    public Apartment? Apartment { get; set; }
    public int? MaGiuong { get; set; }
    public Giuong? Giuong { get; set; }
    public int? RoomRegistrationRequestId { get; set; }
    public StudentRequestForm? RoomRegistrationRequest { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal MonthlyPrice { get; set; }
    public decimal Deposit { get; set; }
    [MaxLength(20)]
    public string Status { get; set; } = "Draft";
    public DateTime? SignedAt { get; set; }
    [MaxLength(450)]
    public string? RecordedByUserId { get; set; }
}
