using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Services;

public sealed class SePayOptions
{
    public bool Enabled { get; set; }
    public string Mode { get; set; } = "Test";
    public bool LiveConfirmed { get; set; }
    public string BankCode { get; set; } = "TPB";
    public string Gateway { get; set; } = "TPBank";
    public string AccountNumber { get; set; } = "";
    public string AccountName { get; set; } = "";
    public string WebhookKey { get; set; } = "";
    public string AuthenticationMode { get; set; } = "ApiKey";
    // Require a dedicated database for sandbox. Never enable sandbox against live invoices.
    public string AllowedDatabase { get; set; } = "";

    public bool Configured => Enabled && (Mode is "Test" or "Live") && (AuthenticationMode is "ApiKey" or "Hmac") &&
        (Mode != "Live" || LiveConfirmed) && WebhookKey.Length >= 32 &&
        Regex.IsMatch(AccountNumber, @"\A[0-9]{6,30}\z") &&
        Regex.IsMatch(BankCode, @"\A[A-Za-z0-9]{2,20}\z") &&
        !string.IsNullOrWhiteSpace(AccountName) && !string.IsNullOrWhiteSpace(Gateway) &&
        !string.IsNullOrWhiteSpace(AllowedDatabase) &&
        !AllowedDatabase.Equals("QuanLyKTX_Rebuild_DB", StringComparison.OrdinalIgnoreCase);

    public bool Authenticate(string? authorization)
    {
        if (!Configured || AuthenticationMode != "ApiKey" || authorization == null || !authorization.StartsWith("Apikey ", StringComparison.OrdinalIgnoreCase)) return false;
        var supplied = Encoding.UTF8.GetBytes(authorization[7..]);
        return CryptographicOperations.FixedTimeEquals(supplied, Encoding.UTF8.GetBytes(WebhookKey));
    }

    public bool AuthenticateSignature(string timestamp, string signature, byte[] rawBody, DateTimeOffset now)
    {
        if (!Configured || AuthenticationMode != "Hmac" ||
            !long.TryParse(timestamp, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var seconds) ||
            seconds < now.ToUnixTimeSeconds() - 300 || seconds > now.ToUnixTimeSeconds() + 300 ||
            !signature.StartsWith("sha256=", StringComparison.Ordinal) || signature.Length != 71) return false;
        byte[] supplied;
        try { supplied = Convert.FromHexString(signature[7..]); }
        catch (FormatException) { return false; }
        var prefix = Encoding.UTF8.GetBytes(timestamp + ".");
        var message = new byte[prefix.Length + rawBody.Length];
        prefix.CopyTo(message, 0);
        rawBody.CopyTo(message, prefix.Length);
        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(WebhookKey), message);
        return CryptographicOperations.FixedTimeEquals(supplied, expected);
    }
}

public sealed class SePayWebhook
{
    public long Id { get; set; }
    public string? Gateway { get; set; }
    public string? AccountNumber { get; set; }
    public string? TransferType { get; set; }
    public decimal TransferAmount { get; set; }
    public string? Code { get; set; }
    public string? Content { get; set; }
    public string? ReferenceCode { get; set; }
}

public static class PaymentRules
{
    public static IQueryable<Invoice> Accessible(ApplicationDbContext db, int residentId) =>
        db.Invoices.Where(i => i.ResidentProfileId == residentId ||
            (i.UtilityReading != null && db.ResidentProfiles.Any(r => r.Id == residentId &&
                r.ApartmentId == i.UtilityReading.ApartmentId && (r.Status == "Đang ở" || r.Status == "Active"))));

    public static async Task Lock(ApplicationDbContext db, string resource, CancellationToken ct = default)
    {
        // SQL Server transaction-owned locks serialize all payment entry points, even across app instances.
        await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @r int; EXEC @r = sys.sp_getapplock @Resource={resource}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=5000; IF @r < 0 THROW 51000, 'Payment is busy; retry later.', 1;", ct);
    }

    public static async Task Complete(ApplicationDbContext db, Invoice invoice, CancellationToken ct = default)
    {
        invoice.Status = "Paid";
        var resident = await db.ResidentProfiles.FindAsync(new object[] { invoice.ResidentProfileId }, ct);
        if (invoice.UtilityReadingId == null && resident?.Status == "Chờ thanh toán" &&
            (invoice.RoomRegistrationRequestId.HasValue ||
             (invoice.Description?.Contains("Phí đăng ký nhận phòng", StringComparison.OrdinalIgnoreCase) ?? false)))
        {
            var signature = invoice.RoomRegistrationRequestId.HasValue && await db.ResidenceContracts.AnyAsync(x =>
                x.RoomRegistrationRequestId == invoice.RoomRegistrationRequestId && x.Status == "Draft", ct);
            resident.Status = signature ? "Chờ ký" : "Đang ở";
        }
    }
}

public sealed class SePayPayments(ApplicationDbContext db, IOptions<SePayOptions> settings)
{
    public SePayOptions Options => settings.Value;
    public bool Ready => Options.Configured && string.Equals(db.Database.GetDbConnection().Database,
        Options.AllowedDatabase, StringComparison.OrdinalIgnoreCase) &&
        (Options.Mode != "Test" || Options.AllowedDatabase.StartsWith("QuanLyKTX_SePayTest_", StringComparison.Ordinal));

    public async Task<Payment?> CreateSession(int invoiceId, int payerId, CancellationToken ct = default)
    {
        if (!Ready) throw new InvalidOperationException("Thanh toán SePay chưa được cấu hình cho database này.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await PaymentRules.Lock(db, $"KTX:Invoice:{invoiceId}", ct);
        var invoice = await PaymentRules.Accessible(db, payerId).SingleOrDefaultAsync(x => x.Id == invoiceId, ct);
        if (invoice == null) return null;
        if (invoice.Status != "Unpaid" || invoice.TotalAmount <= 0 || invoice.TotalAmount != decimal.Truncate(invoice.TotalAmount) ||
            (invoice.RoomRegistrationRequestId.HasValue && (invoice.DueDate == null || invoice.DueDate <= DateTime.Now)))
            throw new InvalidOperationException("Hóa đơn không còn đủ điều kiện thanh toán. Hãy tải lại để kiểm tra.");
        if (await db.Payments.AnyAsync(x => x.InvoiceId == invoiceId && x.Status == "Success", ct))
            throw new InvalidOperationException("Hóa đơn đã có khoản thu thành công; cần đối soát trạng thái.");
        var payment = await db.Payments.SingleOrDefaultAsync(x => x.InvoiceId == invoiceId &&
            x.PayerResidentProfileId == payerId && x.MoiTruong == Options.Mode &&
            (x.Status == "Pending" || x.Status == "Review") && x.MaThanhToan != null, ct);
        if (payment == null)
        {
            payment = new Payment { InvoiceId = invoiceId, PayerResidentProfileId = payerId, Amount = invoice.TotalAmount,
                PaymentMethod = "SePay", MoiTruong = Options.Mode,
                MaThanhToan = (Options.Mode == "Test" ? "KTXT" : "KTXL") + Convert.ToHexString(RandomNumberGenerator.GetBytes(8)) };
            db.Payments.Add(payment);
            await db.SaveChangesAsync(ct);
        }
        else if (payment.Amount != invoice.TotalAmount)
            throw new InvalidOperationException("Số tiền hóa đơn đã thay đổi; cần đối soát trước khi tạo QR.");
        await tx.CommitAsync(ct);
        return payment;
    }

    public static string? ExtractCode(SePayWebhook input)
    {
        // Accept exactly one complete token. Never guess by student name, invoice ID or partial code.
        var codes = Regex.Matches((input.Code ?? "") + " " + (input.Content ?? ""),
            @"(?<![A-Z0-9])KTX[TL][A-F0-9]{16}(?![A-Z0-9])", RegexOptions.IgnoreCase)
            .Select(x => x.Value.ToUpperInvariant()).Distinct().ToArray();
        return codes.Length == 1 ? codes[0] : null;
    }

    public async Task Receive(SePayWebhook input, CancellationToken ct = default)
    {
        if (!Ready) throw new InvalidOperationException("SePay disabled for this database.");
        // Immutable routing lookup outside the serializable transaction. Taking shared
        // payment locks before the invoice lock could deadlock concurrent receipts.
        var code = ExtractCode(input);
        var invoiceId = code == null ? (int?)null : await db.Payments.AsNoTracking().Where(x => x.MaThanhToan == code &&
            x.MoiTruong == Options.Mode).Select(x => (int?)x.InvoiceId).SingleOrDefaultAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await PaymentRules.Lock(db, $"KTX:SePay:{Options.Mode}:{input.Id}", ct);
        // The event application lock already guards this key. Avoid retaining an
        // empty index-range read lock across independent event inserts.
        if (await db.GiaoDichDoiSoats.FromSqlInterpolated($"SELECT * FROM [GiaoDichDoiSoats] WITH (READCOMMITTEDLOCK) WHERE [MoiTruong]={Options.Mode} AND [MaGiaoDichSePay]={input.Id}").AnyAsync(ct))
        { await tx.CommitAsync(ct); return; }

        if (invoiceId.HasValue) await PaymentRules.Lock(db, $"KTX:Invoice:{invoiceId}", ct);
        var payment = code == null ? null : await db.Payments.SingleOrDefaultAsync(x => x.MaThanhToan == code && x.MoiTruong == Options.Mode, ct);
        var invoice = payment == null ? null : await db.Invoices.SingleOrDefaultAsync(x => x.Id == payment.InvoiceId, ct);
        var record = new GiaoDichDoiSoat { MaGiaoDichSePay = input.Id, MoiTruong = Options.Mode,
            MaThanhToan = payment?.Id, NoiDungThanhToan = code, SoTien = input.TransferAmount,
            MaThamChieu = input.ReferenceCode, TrangThai = "CanDoiSoat" };
        var reason = "";
        if (input.TransferType != "in") { record.TrangThai = "BoQua"; reason = "Không phải giao dịch tiền vào."; }
        else if (!string.Equals(input.AccountNumber, Options.AccountNumber, StringComparison.Ordinal) ||
            !string.Equals(input.Gateway, Options.Gateway, StringComparison.OrdinalIgnoreCase)) reason = "Không khớp tài khoản/ngân hàng nhận đã cấu hình.";
        else if (payment == null || invoice == null) reason = "Không tìm thấy một mã thanh toán duy nhất thuộc môi trường này.";
        else if (invoice.Status != "Unpaid" || payment.Status is not ("Pending" or "Review") ||
            await db.Payments.AnyAsync(x => x.InvoiceId == invoice.Id && x.Status == "Success", ct)) reason = "Hóa đơn đã trả, đã hủy hoặc phiên không còn hợp lệ; không thu thêm.";
        else if (invoice.RoomRegistrationRequestId.HasValue && (invoice.DueDate == null || invoice.DueDate <= DateTime.Now)) reason = "Đã hết hạn giữ chỗ; quản lý cần đối soát khoản tiền đã nhận.";
        else if (input.TransferAmount != invoice.TotalAmount || payment.Amount != invoice.TotalAmount) reason = "Số tiền không khớp đầy đủ với hóa đơn và phiên thanh toán.";
        else
        {
            await PaymentRules.Complete(db, invoice, ct);
            payment.Status = "Success";
            payment.TransferCode = $"SePay:{Options.Mode}:{input.Id}";
            payment.PaidAt = DateTime.Now;
            record.TrangThai = "ThanhCong";
            record.LyDo = "Đã đối chiếu và ghi nhận thanh toán.";
            await db.Payments.Where(x => x.InvoiceId == invoice.Id && x.Id != payment.Id &&
                x.MaThanhToan != null && (x.Status == "Pending" || x.Status == "Review"))
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Cancelled"), ct);
        }
        if (reason != "")
        {
            record.LyDo = reason;
            if (record.TrangThai == "CanDoiSoat" && payment?.Status == "Pending") payment.Status = "Review";
        }
        db.GiaoDichDoiSoats.Add(record);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
