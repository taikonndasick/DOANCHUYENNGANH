using QuanLyKTX.Models;

namespace QuanLyKTX.Services;
public static class MonthlyBilling
{
    public static DateOnly Period(DateOnly day) => new(day.Year, day.Month, 1);
    public static bool HasPartialMonth(ResidenceContract contract, DateOnly month)
    {
        month = Period(month);
        return contract.StartDate > month || contract.EndDate < month.AddMonths(1).AddDays(-1);
    }
    public static Invoice Create(ResidenceContract contract, DateOnly month)
    {
        month = Period(month);
        if (month > contract.EndDate || month.AddMonths(1).AddDays(-1) < contract.StartDate)
            throw new ArgumentOutOfRangeException(nameof(month), "Tháng không thuộc kỳ hợp đồng.");
        if (contract.MonthlyPrice < 0) throw new ArgumentOutOfRangeException(nameof(contract));
        if (HasPartialMonth(contract, month))
            throw new InvalidOperationException("Chưa chốt quy tắc thu tiền tháng không đủ ngày; chưa phát hành khoản thu này.");
        return new Invoice
        {
            InvoiceCode = $"TP-{contract.Id}-{month:yyyyMM}", ResidenceContractId = contract.Id,
            ResidentProfileId = contract.ResidentProfileId, BillingPeriod = month, InvoiceKind = "TienPhong",
            TotalAmount = contract.MonthlyPrice, Status = contract.MonthlyPrice == 0 ? "Paid" : "Unpaid",
            DueDate = DateTime.Now.AddDays(15), Description = $"Tiền phòng tháng {month:MM/yyyy}, hợp đồng {contract.ContractNumber}",
            ChiTietHoaDons = [new ChiTietHoaDon { TenKhoanThu = $"Tiền phòng tháng {month:MM/yyyy}",
                SoLuong = 1, DonGia = contract.MonthlyPrice, ThanhTien = contract.MonthlyPrice }]
        };
    }
}
