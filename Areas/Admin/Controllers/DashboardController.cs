using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Services;

namespace QuanLyKTX.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _context;
        public DashboardController(ApplicationDbContext context) { _context = context; }

        public async Task<IActionResult> Index(decimal? increasePercent, int? buildingId, int? year, int? month)
        {
            if (year is < 2000 or > 9998 || month is < 1 or > 12) return BadRequest("Kỳ thống kê không hợp lệ.");
            var rooms = _context.Apartments.Where(x => buildingId == null || x.BuildingId == buildingId);
            var residents = _context.ResidentProfiles.Where(x => buildingId == null || x.Apartment!.BuildingId == buildingId);
            var invoices = _context.Invoices.Where(x => buildingId == null ||
                (x.UtilityReading != null ? x.UtilityReading.Apartment!.BuildingId == buildingId : x.ResidentProfile!.Apartment!.BuildingId == buildingId));
            ViewBag.Buildings = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(await _context.Buildings.OrderBy(x => x.Name).ToListAsync(), "Id", "Name", buildingId);
            ViewBag.Year = year; ViewBag.Month = month;
            ViewBag.TotalResidents = await residents.CountAsync();
            ViewBag.PendingRegistrations = _context.StudentRegistrations.Count(x => x.Status == "Chờ duyệt");
            ViewBag.PendingForms = await _context.StudentRequestForms.CountAsync(x => x.Status == "Chờ duyệt" &&
                (buildingId == null || x.ResidentProfile!.Apartment!.BuildingId == buildingId));
            ViewBag.UnpaidInvoices = await invoices.CountAsync(x => x.Status == "Unpaid");
            ViewBag.TotalRooms = await rooms.CountAsync();
            var admissionRooms = BedAllocation.RoomsForAdmission(_context);
            ViewBag.AvailableRooms = await rooms.CountAsync(x => admissionRooms.Any(r => r.Id == x.Id));
            ViewBag.TotalBeds = await _context.Giuongs.CountAsync(x => buildingId == null || x.Phong!.BuildingId == buildingId);
            ViewBag.FreeBeds = await BedAllocation.AvailableBeds(_context)
                .CountAsync(x => buildingId == null || x.Phong!.BuildingId == buildingId);
            ViewBag.UnassignedBeds = await BedAllocation.Unassigned(_context)
                .CountAsync(x => buildingId == null || x.Apartment!.BuildingId == buildingId);
            ViewBag.OverCapacityRooms = await rooms.CountAsync(x => x.CurrentOccupancy > x.MaxOccupancy);
            ViewBag.PendingRepairs = await _context.RepairWorkOrders.CountAsync(x => x.Status != "Hoàn thành" && x.Status != "Đã đóng" &&
                (buildingId == null || x.StudentRequestForm!.RoomAsset!.Apartment!.BuildingId == buildingId));
            ViewBag.RecentNotifications = _context.Notifications.OrderByDescending(n => n.CreatedAt).Take(3).ToList();
            var usableRooms = await rooms.Where(x => x.Status != "Bảo trì" && x.Status != "Ngưng sử dụng")
                .Select(x => new { x.CurrentOccupancy, x.MaxOccupancy }).ToListAsync();
            var capacity = usableRooms.Sum(x => (long)x.MaxOccupancy);
            var occupied = usableRooms.Sum(x => (long)x.CurrentOccupancy);
            ViewBag.OccupancyPercent = capacity == 0 ? 0 : Math.Round(100m * occupied / capacity, 1);
            ViewBag.FreeSeats = usableRooms.Sum(x => Math.Max(0L, x.MaxOccupancy - (long)x.CurrentOccupancy));

            var now = new DateTime(year ?? DateTime.Today.Year, month ?? DateTime.Today.Month, 1);
            var firstMonth = new DateTime(now.Year, now.Month, 1).AddMonths(-5);
            var endMonth = now.AddMonths(1);
            var revenue = await _context.Payments.Where(x => x.Status == "Success" && x.PaidAt >= firstMonth && x.PaidAt < endMonth &&
                (buildingId == null || invoices.Any(i => i.Id == x.InvoiceId)))
                .GroupBy(x => new { x.PaidAt.Year, x.PaidAt.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(x => x.Amount) }).ToListAsync();
            ViewBag.Revenue = Enumerable.Range(0, 6).Select(offset =>
            {
                var pointMonth = firstMonth.AddMonths(offset);
                var amount = revenue.SingleOrDefault(x => x.Year == pointMonth.Year && x.Month == pointMonth.Month)?.Total ?? 0;
                return (pointMonth.ToString("MM/yyyy"), amount);
            }).ToList();

            ViewBag.Unpaid = await invoices.Where(x => x.Status == "Unpaid").OrderBy(x => x.DueDate)
                .Select(x => new DebtRow(x.Id, x.InvoiceCode, x.ResidentProfile!.FullName, x.DueDate, x.TotalAmount))
                .Take(20).ToListAsync();

            if (increasePercent is > 0 and <= 10000)
            {
                var latest = DateOnly.FromDateTime(new DateTime(now.Year, now.Month, 1));
                var from = latest.AddMonths(-2);
                var readings = await _context.UtilityReadings.Where(x => x.Period >= from && x.Period <= latest &&
                    (buildingId == null || x.Apartment!.BuildingId == buildingId))
                    .Select(x => new MeterRow(x.ApartmentId, x.Apartment!.ApartmentCode, x.Period,
                        x.NewElectricity - x.OldElectricity, x.NewWater - x.OldWater)).ToListAsync();
                var multiplier = 1 + increasePercent.Value / 100;
                ViewBag.UtilityAlerts = readings.GroupBy(x => x.RoomId).Select(g => g.OrderByDescending(x => x.Period).Take(2).ToArray())
                    .Where(pair => pair.Length == 2 && pair[0].Period == pair[1].Period.AddMonths(1) &&
                        ((pair[1].Electricity > 0 && pair[0].Electricity >= pair[1].Electricity * multiplier) ||
                         (pair[1].Water > 0 && pair[0].Water >= pair[1].Water * multiplier)))
                    .Select(pair => pair[0]).ToList();
            }

            ViewBag.IncreasePercent = increasePercent;
            return View();
        }

        public record DebtRow(int Id, string Code, string Student, DateTime? DueDate, decimal Total);
        public record MeterRow(int RoomId, string Room, DateOnly Period, decimal Electricity, decimal Water);
    }
}
