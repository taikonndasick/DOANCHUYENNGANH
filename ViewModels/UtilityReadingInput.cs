using System.ComponentModel.DataAnnotations;

namespace QuanLyKTX.ViewModels;

public class UtilityReadingInput
{
    public int Id { get; set; }
    [Range(1, int.MaxValue)]
    public int ApartmentId { get; set; }

    [Range(1, int.MaxValue)]
    public int LeaderId { get; set; }

    [Required]
    public string Period { get; set; } = string.Empty;

    [Range(typeof(decimal), "0", "999999999.999", ParseLimitsInInvariantCulture = true)]
    public decimal OldElectricity { get; set; }

    [Range(typeof(decimal), "0", "999999999.999", ParseLimitsInInvariantCulture = true)]
    public decimal NewElectricity { get; set; }

    [Range(typeof(decimal), "0", "999999999.999", ParseLimitsInInvariantCulture = true)]
    public decimal OldWater { get; set; }

    [Range(typeof(decimal), "0", "999999999.999", ParseLimitsInInvariantCulture = true)]
    public decimal NewWater { get; set; }

    [Range(typeof(decimal), "0", "999999999.99", ParseLimitsInInvariantCulture = true)]
    public decimal WasteFee { get; set; }

    public IFormFile? ElectricityPhoto { get; set; }

    public IFormFile? WaterPhoto { get; set; }
}
