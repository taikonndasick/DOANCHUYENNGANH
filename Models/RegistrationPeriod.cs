using System.ComponentModel.DataAnnotations;

namespace QuanLyKTX.Models;

public class RegistrationPeriod
{
    public int Id { get; set; }
    [Required, MaxLength(150)]
    public string Name { get; set; } = string.Empty;
    [MaxLength(20)]
    public string Purpose { get; set; } = "Residence";
    public DateTime OpensAt { get; set; }
    public DateTime ClosesAt { get; set; }
    public DateOnly ResidenceStart { get; set; }
    public DateOnly ResidenceEnd { get; set; }
    public decimal? RenewalFee { get; set; }
}