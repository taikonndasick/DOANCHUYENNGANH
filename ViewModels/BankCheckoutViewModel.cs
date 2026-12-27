using System.Globalization;
using QuanLyKTX.Models;
using QuanLyKTX.Services;
namespace QuanLyKTX.ViewModels;
public sealed record BankCheckoutViewModel(Payment Payment, SePayOptions Options)
{
    public string QrUrl => "https://qr.sepay.vn/img?acc=" + Uri.EscapeDataString(Options.AccountNumber) +
        "&bank=" + Uri.EscapeDataString(Options.BankCode) + "&amount=" +
        Payment.Amount.ToString("0", CultureInfo.InvariantCulture) + "&des=" + Uri.EscapeDataString(Payment.MaThanhToan!);
}
