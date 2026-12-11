using System.ComponentModel.DataAnnotations;

namespace QuanLyKTX.Models;

public class DormKnowledgeArticle
{
    public int Id { get; set; }
    [Required, MaxLength(150)]
    public string Title { get; set; } = string.Empty;
    [Required, MaxLength(500)]
    public string Keywords { get; set; } = string.Empty;
    [Required, MaxLength(4000)]
    public string Answer { get; set; } = string.Empty;
    [Required, MaxLength(300)]
    public string SourceReference { get; set; } = string.Empty;
    [Required, MaxLength(50)]
    public string Code { get; set; } = string.Empty;
    [Required, MaxLength(20)]
    public string Category { get; set; } = "NoiQuy";
    [Required, MaxLength(30)]
    public string Version { get; set; } = "1.0";
    [Required, MaxLength(20)]
    public string Status { get; set; } = "Nhap";
    [MaxLength(20)]
    public string? WorkflowKey { get; set; }
    public bool PublicReviewed { get; set; }
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
