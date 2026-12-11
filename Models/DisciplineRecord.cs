using System.ComponentModel.DataAnnotations;

namespace QuanLyKTX.Models;

public class DisciplineRecord
{
    public int Id { get; set; }
    public int ResidenceContractId { get; set; }
    public ResidenceContract? ResidenceContract { get; set; }
    public DateOnly TermStart { get; set; }
    public DateOnly EventDate { get; set; }
    [MaxLength(150)]
    public string Category { get; set; } = string.Empty;
    public int Points { get; set; }
    public string? Note { get; set; }
    public byte[]? Evidence { get; set; }
    [MaxLength(20)]
    public string? EvidenceType { get; set; }
    [MaxLength(450)]
    public string? RecordedBy { get; set; }
    public bool RequiresExplanation { get; set; }
    [MaxLength(4000)] public string? Explanation { get; set; }
    public DateTime? ExplanationSubmittedAt { get; set; }
    public DateTime? ExplanationReviewedAt { get; set; }
    [MaxLength(1000)] public string? ReviewNote { get; set; }
}
