namespace QuanLyKTX.Models;

public class UtilityReading
{
    public int Id { get; set; }
    public int ApartmentId { get; set; }
    public Apartment? Apartment { get; set; }
    public DateOnly Period { get; set; }
    public int? ProposedLeaderId { get; set; }
    public decimal OldElectricity { get; set; }
    public decimal NewElectricity { get; set; }
    public decimal OldWater { get; set; }
    public decimal NewWater { get; set; }
    public byte[] ElectricityPhoto { get; set; } = [];
    public byte[] WaterPhoto { get; set; } = [];
    public ICollection<ChiTietHoaDon> Lines { get; set; } = [];
}

public class UtilityRateBand
{
    public int Id { get; set; }
    public string Utility { get; set; } = string.Empty;
    public int Tier { get; set; }
    public decimal? UpperLimit { get; set; }
    public decimal UnitPrice { get; set; }
}

public class UtilityAlertPolicy
{
    public int Id { get; set; }
    public decimal? IncreasePercent { get; set; }
}
