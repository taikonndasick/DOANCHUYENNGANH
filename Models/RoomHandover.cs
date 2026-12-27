using System.ComponentModel.DataAnnotations;

namespace QuanLyKTX.Models;

public class RoomAsset
{
    public int Id { get; set; }
    public int ApartmentId { get; set; }
    public Apartment? Apartment { get; set; }
    [Required, MaxLength(150)]
    public string Name { get; set; } = string.Empty;
    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }
    [Required, MaxLength(100)]
    public string Condition { get; set; } = string.Empty;
}

public class RoomHandover
{
    public int Id { get; set; }
    public int ResidenceHistoryId { get; set; }
    public ResidenceHistory? ResidenceHistory { get; set; }
    [MaxLength(20)]
    public string Kind { get; set; } = "CheckIn";
    public DateTime CreatedAt { get; set; }
    public decimal? Electricity { get; set; }
    public decimal? Water { get; set; }
    public string AssetSnapshot { get; set; } = string.Empty;
    [MaxLength(450)]
    public string? RecordedBy { get; set; }
    public DateTime? ReadyAt { get; set; }
    public const string SystemConfirmation = "Hệ thống";

    public string ConfirmationLabel => (ConfirmedAt.HasValue, Kind, ConfirmedBy) switch
    {
        (false, _, _) => "Chờ xác nhận",
        (true, "CheckIn", SystemConfirmation) => "Hết hạn phản hồi",
        (true, "CheckIn", null or "") => "Đã ghi nhận",
        (true, "CheckIn", _) => "Sinh viên đã xác nhận",
        _ => "Quản lý đã kiểm kê"
    };

    public DateTime? ConfirmedAt { get; set; }
    [MaxLength(450)]
    public string? ConfirmedBy { get; set; }
    public string? StudentCondition { get; set; }
    [MaxLength(2000)] public string? DiscrepancyFeedback { get; set; }
}
