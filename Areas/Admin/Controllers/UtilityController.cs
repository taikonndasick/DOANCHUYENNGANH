using System.Data;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;
using QuanLyKTX.Services;
using QuanLyKTX.ViewModels;

namespace QuanLyKTX.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public class UtilityController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        ViewBag.Drafts = await db.UtilityReadings.Include(x => x.Apartment).Where(x =>
            !db.Invoices.Any(i => i.UtilityReadingId == x.Id)).OrderByDescending(x => x.Period).ToListAsync();
        return View(await db.Invoices.AsNoTracking()
        .Where(x => x.UtilityReadingId != null)
        .Include(x => x.ResidentProfile).Include(x => x.UtilityReading).ThenInclude(x => x!.Apartment)
        .OrderByDescending(x => x.Id).Select(x => new UtilityInvoiceSummary(
            x.Id, x.UtilityReadingId!.Value, x.UtilityReading!.Apartment!.ApartmentCode,
            x.UtilityReading.Period, x.ResidentProfile!.FullName, x.TotalAmount, x.Status)).ToListAsync());
    }

    public async Task<IActionResult> Alerts()
    {
        ViewBag.Threshold = await db.UtilityAlertPolicies.Where(x => x.Id == 1)
            .Select(x => x.IncreasePercent).SingleAsync();
        return View(await (from alert in db.CanhBaoThongMinhs.AsNoTracking()
            join reading in db.UtilityReadings on alert.MaDoiTuong equals reading.Id
            where alert.LoaiDoiTuong == "ChiSoDienNuoc" && alert.HienThiDienNuoc &&
                alert.ChiSoKyTruoc != null && alert.ChiSoKyNay != null && alert.NguongTangPhanTram != null
            orderby alert.NgayPhatHien descending, alert.MaCanhBao descending
            select new AlertRow(reading.Apartment!.ApartmentCode, reading.Period, alert.LoaiCanhBao,
                alert.ChiSoKyTruoc!.Value, alert.ChiSoKyNay!.Value, alert.NguongTangPhanTram!.Value)).ToListAsync());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Alerts(decimal? threshold)
    {
        if (!ModelState.IsValid || threshold is <= 0 or > 10000 ||
            (threshold.HasValue && decimal.Round(threshold.Value, 2) != threshold.Value))
        {
            TempData["AlertError"] = "Nhập ngưỡng lớn hơn 0, tối đa 10000% hoặc để trống để tắt.";
            return RedirectToAction(nameof(Alerts));
        }
        await db.UtilityAlertPolicies.Where(x => x.Id == 1)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IncreasePercent, threshold));
        return RedirectToAction(nameof(Alerts));
    }

    public record AlertRow(string Room, DateOnly Period, string Utility, decimal Previous, decimal Current, decimal Threshold);

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Rates()
    {
        var rates = await db.UtilityRateBands.OrderBy(x => x.Tier).ToListAsync();
        ViewBag.Electricity = FormatRates(rates.Where(x => x.Utility == "Electricity"));
        ViewBag.Water = FormatRates(rates.Where(x => x.Utility == "Water"));
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Rates(string? electricity, string? water)
    {
        var electricBands = UtilityPricing.ParseBands("Electricity", electricity);
        var waterBands = UtilityPricing.ParseBands("Water", water);
        if (electricBands == null || waterBands == null)
        {
            ModelState.AddModelError(string.Empty, "Các mốc phải tăng dần, đơn giá không âm và bậc cuối dùng *.");
            ViewBag.Electricity = electricity;
            ViewBag.Water = water;
            return View();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await db.UtilityRateBands.ExecuteDeleteAsync();
        db.UtilityRateBands.AddRange(electricBands.Concat(waterBands));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index));
    }

    private static string FormatRates(IEnumerable<UtilityRateBand> bands) =>
        string.Join("\n", bands.Select(x =>
            $"{x.UpperLimit?.ToString(CultureInfo.InvariantCulture) ?? "*"}:{x.UnitPrice.ToString(CultureInfo.InvariantCulture)}"));

    public async Task<IActionResult> Create(int? apartmentId)
    {
        var input = new UtilityReadingInput { ApartmentId = apartmentId ?? 0, Period = DateTime.Today.ToString("yyyy-MM") };
        await LoadChoices(input);
        return View(input);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var reading = await db.UtilityReadings.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == id &&
            !db.Invoices.Any(i => i.UtilityReadingId == x.Id));
        if (reading == null) return Conflict("Chỉ được sửa chỉ số chưa phát hành hóa đơn.");
        var input = new UtilityReadingInput { Id = id, ApartmentId = reading.ApartmentId, LeaderId = reading.ProposedLeaderId ?? 0,
            Period = reading.Period.ToString("yyyy-MM"), OldElectricity = reading.OldElectricity, NewElectricity = reading.NewElectricity,
            OldWater = reading.OldWater, NewWater = reading.NewWater, WasteFee = reading.Lines.Where(x => x.Utility == "Waste").Sum(x => x.Amount) };
        await LoadChoices(input);
        return View(nameof(Create), input);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Issue(int id)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var reading = await db.UtilityReadings.Include(x => x.Lines).Include(x => x.Apartment).SingleOrDefaultAsync(x => x.Id == id);
        if (reading?.ProposedLeaderId == null || await db.Invoices.AnyAsync(x => x.UtilityReadingId == id))
            return Conflict("Chỉ số đã lập hóa đơn hoặc thiếu sinh viên đại diện phòng.");
        if (!await CurrentResidents(reading.ApartmentId).AnyAsync(x => x.Id == reading.ProposedLeaderId))
            return Conflict("Sinh viên đại diện không còn cư trú trong phòng; cần cập nhật bản ghi chỉ số.");
        var total = reading.Lines.Sum(x => x.Amount);
        db.Invoices.Add(new Invoice { InvoiceCode = $"DN-{reading.ApartmentId}-{reading.Period:yyyyMM}",
            UtilityReadingId = id, ResidentProfileId = reading.ProposedLeaderId.Value, InvoiceKind = "DienNuoc",
            BillingPeriod = reading.Period, TotalAmount = total, Status = total == 0 ? "Paid" : "Unpaid", DueDate = DateTime.Now.AddDays(15),
            Description = $"Điện nước phòng {reading.Apartment!.ApartmentCode}, kỳ {reading.Period:MM/yyyy}",
            ChiTietHoaDons = reading.Lines.ToList() });
        db.Notifications.Add(new Notification { RecipientResidentId = reading.ProposedLeaderId.Value,
            Title = "Hóa đơn điện nước mới", Content = $"Phòng {reading.Apartment!.ApartmentCode}, kỳ {reading.Period:MM/yyyy}: {total:N0} đồng." });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> Create(UtilityReadingInput input)
    {
        var validPeriod = DateOnly.TryParseExact(input.Period + "-01", "yyyy-MM-dd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var period);
        if (!validPeriod || period > DateOnly.FromDateTime(DateTime.Today))
            ModelState.AddModelError(nameof(input.Period), "Kỳ hóa đơn không hợp lệ.");
        if (input.NewElectricity < input.OldElectricity || input.NewWater < input.OldWater)
            ModelState.AddModelError(string.Empty, "Chỉ số mới phải lớn hơn hoặc bằng chỉ số cũ.");

        var electricPhoto = await ReadPhoto(input.ElectricityPhoto);
        var waterPhoto = await ReadPhoto(input.WaterPhoto);
        if (input.Id > 0)
        {
            var existing = await db.UtilityReadings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == input.Id);
            if (existing == null) return NotFound();
            if (input.ElectricityPhoto == null) electricPhoto = existing.ElectricityPhoto;
            if (input.WaterPhoto == null) waterPhoto = existing.WaterPhoto;
        }
        if (electricPhoto == null || waterPhoto == null)
            ModelState.AddModelError(string.Empty, "Cần ảnh PNG hoặc JPEG của cả hai đồng hồ, tối đa 5 MB mỗi ảnh.");
        if (!ModelState.IsValid) return await InvalidInput(input);

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            UtilityReading? editing = null;
            if (input.Id > 0)
            {
                editing = await db.UtilityReadings.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == input.Id);
                if (editing == null || editing.ApartmentId != input.ApartmentId || editing.Period != period ||
                    await db.Invoices.AnyAsync(x => x.UtilityReadingId == input.Id) ||
                    await db.UtilityReadings.AnyAsync(x => x.ApartmentId == input.ApartmentId && x.Period > period))
                    return Conflict("Không thể sửa bản ghi đã phát hành, đã có kỳ tiếp theo hoặc đổi phòng/kỳ.");
            }
            var apartment = await db.Apartments.FindAsync(input.ApartmentId);
            var eligibleLeader = await CurrentResidents(input.ApartmentId).AnyAsync(x => x.Id == input.LeaderId);
            if (apartment == null || !eligibleLeader)
            {
                ModelState.AddModelError(nameof(input.LeaderId), "Trưởng phòng phải là sinh viên đang ở phòng này.");
                return await InvalidInput(input);
            }

            var previous = await db.UtilityReadings.Where(x => x.ApartmentId == input.ApartmentId && x.Id != input.Id)
                .OrderByDescending(x => x.Period)
                .Select(x => new { x.Period, x.OldElectricity, x.NewElectricity, x.OldWater, x.NewWater }).FirstOrDefaultAsync();
            if (previous != null && (period != previous.Period.AddMonths(1) ||
                input.OldElectricity != previous.NewElectricity || input.OldWater != previous.NewWater))
            {
                ModelState.AddModelError(string.Empty, "Kỳ mới phải liền sau kỳ gần nhất và chỉ số cũ phải khớp chỉ số chốt của kỳ đó.");
                return await InvalidInput(input);
            }

            var bands = await db.UtilityRateBands.ToListAsync();
            if (!bands.Any(x => x.Utility == "Electricity" && x.UpperLimit == null) ||
                !bands.Any(x => x.Utility == "Water" && x.UpperLimit == null))
            {
                ModelState.AddModelError(string.Empty, "Cần cấu hình bậc giá điện và nước trước khi lập hóa đơn.");
                return await InvalidInput(input);
            }

            var reading = new UtilityReading
            {
                ApartmentId = apartment.Id,
                Period = period,
                OldElectricity = input.OldElectricity,
                NewElectricity = input.NewElectricity,
                OldWater = input.OldWater,
                NewWater = input.NewWater,
                ElectricityPhoto = electricPhoto!,
                WaterPhoto = waterPhoto!,
                Lines = UtilityPricing.Calculate(input.NewElectricity - input.OldElectricity,
                        bands.Where(x => x.Utility == "Electricity"))
                    .Concat(UtilityPricing.Calculate(input.NewWater - input.OldWater,
                        bands.Where(x => x.Utility == "Water"))).ToList()
            };
            if (input.WasteFee > 0)
                reading.Lines.Add(new ChiTietHoaDon
                {
                    TenKhoanThu = "Waste", Tier = 1, SoLuong = 1, DonGia = input.WasteFee, ThanhTien = input.WasteFee
                });

            var total = reading.Lines.Sum(x => x.Amount);
            if (total > 9999999999999999.99m || reading.Lines.Any(x => decimal.Round(x.Quantity, 3) != x.Quantity))
            {
                ModelState.AddModelError(string.Empty, "Chỉ số chỉ hỗ trợ ba chữ số thập phân và tổng tiền phải nằm trong giới hạn.");
                return await InvalidInput(input);
            }

            var threshold = await db.UtilityAlertPolicies.Where(x => x.Id == 1)
                .Select(x => x.IncreasePercent).SingleAsync();
            var alerts = new List<UtilityAlertValues>();
            if (previous != null && threshold is decimal alertThreshold)
            {
                AddAlert(alerts, "Electricity", previous.NewElectricity - previous.OldElectricity,
                    input.NewElectricity - input.OldElectricity, alertThreshold);
                AddAlert(alerts, "Water", previous.NewWater - previous.OldWater,
                    input.NewWater - input.OldWater, alertThreshold);
            }

            reading.ProposedLeaderId = input.LeaderId;
            if (editing == null) db.UtilityReadings.Add(reading);
            else
            {
                db.RemoveRange(editing.Lines);
                editing.OldElectricity = reading.OldElectricity; editing.NewElectricity = reading.NewElectricity;
                editing.OldWater = reading.OldWater; editing.NewWater = reading.NewWater;
                editing.ElectricityPhoto = reading.ElectricityPhoto; editing.WaterPhoto = reading.WaterPhoto;
                editing.ProposedLeaderId = reading.ProposedLeaderId;
                editing.Lines = reading.Lines;
                reading = editing;
                await db.CanhBaoThongMinhs.Where(x => x.LoaiDoiTuong == "ChiSoDienNuoc" && x.MaDoiTuong == reading.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.TrangThai, "DaXuLy")
                        .SetProperty(x => x.HienThiDienNuoc, false));
            }
            await db.SaveChangesAsync();
            foreach (var alert in alerts)
            {
                var existingAlert = await db.CanhBaoThongMinhs.SingleOrDefaultAsync(x => x.LoaiCanhBao == alert.Utility &&
                    x.LoaiDoiTuong == "ChiSoDienNuoc" && x.MaDoiTuong == reading.Id);
                var record = existingAlert ?? new CanhBaoThongMinh {
                    LoaiCanhBao = alert.Utility, LoaiDoiTuong = "ChiSoDienNuoc", MaDoiTuong = reading.Id,
                    TieuDe = $"Tiêu thụ {alert.Utility} tăng bất thường",
                    DeXuatXuLy = "Kiểm tra đồng hồ, thiết bị và khả năng rò rỉ; phân công kỹ thuật xác minh." };
                record.NoiDung = $"Phòng {apartment.ApartmentCode}, kỳ {period:MM/yyyy}: {alert.PreviousUsage} → {alert.CurrentUsage}.";
                record.TrangThai = "ChuaXuLy";
                record.NgayPhatHien = DateTime.Now;
                record.ChiSoKyTruoc = alert.PreviousUsage;
                record.ChiSoKyNay = alert.CurrentUsage;
                record.NguongTangPhanTram = alert.ThresholdPercent;
                record.HienThiDienNuoc = true;
                if (existingAlert == null) db.CanhBaoThongMinhs.Add(record);
            }
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 or 2601 or 2627 })
        {
            ModelState.AddModelError(string.Empty, "Kỳ hóa đơn đã tồn tại hoặc dữ liệu vừa thay đổi.");
            return await InvalidInput(input);
        }
    }

    public async Task<IActionResult> Photo(int id, bool water)
    {
        var photo = await db.UtilityReadings.Where(x => x.Id == id)
            .Select(x => water ? x.WaterPhoto : x.ElectricityPhoto).SingleOrDefaultAsync();
        if (photo == null || photo.Length < 3) return NotFound();
        var png = photo[0] == 137;
        return File(photo, png ? "image/png" : "image/jpeg");
    }

    private async Task<IActionResult> InvalidInput(UtilityReadingInput input)
    {
        await LoadChoices(input);
        return View(nameof(Create), input);
    }

    private async Task LoadChoices(UtilityReadingInput input)
    {
        ViewBag.Apartments = new SelectList(await db.Apartments.OrderBy(x => x.ApartmentCode).ToListAsync(),
            "Id", "ApartmentCode", input.ApartmentId);
        ViewBag.Leaders = new SelectList(await CurrentResidents(input.ApartmentId).OrderBy(x => x.FullName).ToListAsync(),
            "Id", "FullName", input.LeaderId);
    }

    private IQueryable<ResidentProfile> CurrentResidents(int roomId) => db.ResidentProfiles.Where(x =>
        x.ApartmentId == roomId && (x.Status == "Đang ở" || x.Status == "Active"));

    private sealed record UtilityAlertValues(string Utility, decimal PreviousUsage, decimal CurrentUsage, decimal ThresholdPercent);

    private static void AddAlert(List<UtilityAlertValues> alerts, string utility, decimal baseline, decimal current, decimal threshold)
    {
        if (baseline <= 0 || current < baseline * (1 + threshold / 100)) return;
        alerts.Add(new UtilityAlertValues(utility, baseline, current, threshold));
    }

    private static async Task<byte[]?> ReadPhoto(IFormFile? photo)
    {
        if (photo == null || photo.Length is < 8 or > 5 * 1024 * 1024) return null;
        await using var stream = new MemoryStream((int)photo.Length);
        await photo.CopyToAsync(stream);
        var data = stream.ToArray();
        if (data.Length < 8) return null;
        return data.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ||
            (data[0] == 255 && data[1] == 216 && data[2] == 255) ? data : null;
    }

    public record UtilityInvoiceSummary(int InvoiceId, int ReadingId, string Room, DateOnly Period,
        string Leader, decimal Total, string Status);
}
