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
    public ICollection<UtilityInvoiceLine> Lines { get; set; } = [];
    public ICollection<UtilityAlert> Alerts { get; set; } = [];
}

public class UtilityRateBand
{
    public int Id { get; set; }
    public string Utility { get; set; } = string.Empty;
    public int Tier { get; set; }
    public decimal? UpperLimit { get; set; }
    public decimal UnitPrice { get; set; }
}

public class UtilityInvoiceLine
{
    public int Id { get; set; }
    public int UtilityReadingId { get; set; }
    public string Utility { get; set; } = string.Empty;
    public int Tier { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
}
public class UtilityAlertPolicy
{
    public int Id { get; set; }
    public decimal? IncreasePercent { get; set; }
}

public class UtilityAlert
{
    public int Id { get; set; }
    public int UtilityReadingId { get; set; }
    public UtilityReading? UtilityReading { get; set; }
    public string Utility { get; set; } = string.Empty;
    public decimal PreviousUsage { get; set; }
    public decimal CurrentUsage { get; set; }
    public decimal ThresholdPercent { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
