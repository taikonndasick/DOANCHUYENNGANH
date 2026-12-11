using QuanLyKTX.Models;

namespace QuanLyKTX.ViewModels;

public sealed class StudentUtilityViewModel
{
    public string? Room { get; init; }
    public int Year { get; init; }
    public int? Month { get; init; }
    public IReadOnlyList<int> Years { get; init; } = [];
    public IReadOnlyList<Invoice> Invoices { get; init; } = [];
}
