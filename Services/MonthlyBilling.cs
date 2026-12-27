using QuanLyKTX.Models;

namespace QuanLyKTX.Services;

public static class MonthlyBilling
{
    public static DateOnly Period(DateOnly day) => new(day.Year, day.Month, 1);

    public static Invoice Create(ResidenceContract contract, DateOnly month, DateOnly? actualEnd = null)
    {
        month = Period(month);
        var daysInMonth = DateTime.DaysInMonth(month.Year, month.Month);
        var monthEnd = month.AddDays(daysInMonth - 1);
        var contractEnd = actualEnd is DateOnly end && end < contract.EndDate ? end : contract.EndDate;
        var firstDay = contract.StartDate > month ? contract.StartDate : month;
        var lastDay = contractEnd < monthEnd ? contractEnd : monthEnd;
        if (lastDay < firstDay)
            throw new ArgumentOutOfRangeException(nameof(month), "Tháng không thuộc kỳ hợp đồng.");
        if (contract.MonthlyPrice < 0)
            throw new ArgumentOutOfRangeException(nameof(contract));

        var days = lastDay.DayNumber - firstDay.DayNumber + 1;
        var isPartial = days < daysInMonth;
        var amount = isPartial
            ? decimal.Round(contract.MonthlyPrice * days / daysInMonth, 0, MidpointRounding.AwayFromZero)
            : contract.MonthlyPrice;
        var item = $"Tiền phòng tháng {month:MM/yyyy}";
        var description = $"{item}, hợp đồng {contract.ContractNumber}";
        if (isPartial)
        {
            item += $" ({days}/{daysInMonth} ngày)";
            description += $" từ {firstDay:dd/MM/yyyy} đến {lastDay:dd/MM/yyyy}. " +
                $"{contract.MonthlyPrice:N0} đ × {days}/{daysInMonth} ngày = {amount:N0} đ.";
        }

        return new Invoice
        {
            InvoiceCode = $"TP-{contract.Id}-{month:yyyyMM}", ResidenceContract = contract,
            ResidenceContractId = contract.Id > 0 ? contract.Id : null,
            ResidentProfileId = contract.ResidentProfileId, BillingPeriod = month, InvoiceKind = "TienPhong",
            TotalAmount = amount, Status = amount == 0 ? "Paid" : "Unpaid",
            DueDate = DateTime.Now.AddDays(15), Description = description,
            ChiTietHoaDons = [new ChiTietHoaDon { TenKhoanThu = item, SoLuong = 1, DonGia = amount, ThanhTien = amount }]
        };
    }

    public static IQueryable<Invoice> LegacyRentInvoices(IQueryable<Invoice> invoices, ResidenceContract contract) =>
        invoices.Where(x => x.Status != "Cancelled" && x.BillingPeriod == null &&
            (x.ResidenceContractId == contract.Id ||
             (contract.RoomRegistrationRequestId != null && x.RoomRegistrationRequestId == contract.RoomRegistrationRequestId) ||
             (x.ResidentProfileId == contract.ResidentProfileId && x.Description != null &&
              (x.Description.Contains("Tiền phòng") || x.Description.Contains("Phí đăng ký nhận phòng")))));
}
