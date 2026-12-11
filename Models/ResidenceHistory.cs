using System.ComponentModel.DataAnnotations;

namespace QuanLyKTX.Models;

public class ResidenceHistory
{
    public int Id { get; set; }
    public int ResidenceContractId { get; set; }
    public ResidenceContract? ResidenceContract { get; set; }
    public int ApartmentId { get; set; }
    public Apartment? Apartment { get; set; }
    public int? MaGiuong { get; set; }
    public Giuong? Giuong { get; set; }
    public DateTime MovedInAt { get; set; }
    public DateTime? MovedOutAt { get; set; }
    [MaxLength(50)]
    public string? MoveOutReason { get; set; }
}
