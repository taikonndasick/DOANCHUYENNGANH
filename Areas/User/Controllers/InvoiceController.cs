using QuanLyKTX.Data;
using QuanLyKTX.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Text.RegularExpressions;

namespace QuanLyKTX.Areas.User.Controllers
{
    [Area("User")]
    [Authorize(Roles = "User")]
    public class InvoiceController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public InvoiceController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var resident = await GetCurrentResidentAsync();
            if (resident == null) return Challenge();

            var invoices = await AccessibleInvoices(resident.Id)
                .OrderByDescending(i => i.CreatedAt)
                .ToListAsync();

            return View(invoices);
        }

        public async Task<IActionResult> Details(int id)
        {
            var resident = await GetCurrentResidentAsync();
            if (resident == null) return Challenge();

            var invoice = await AccessibleInvoices(resident.Id)
                .Include(i => i.ChiTietHoaDons)
                .Include(i => i.ResidentProfile)
                    .ThenInclude(r => r!.Apartment)
                .Include(i => i.UtilityReading).ThenInclude(x => x!.Lines)
                .FirstOrDefaultAsync(i => i.Id == id);

            if (invoice == null) return NotFound();

            return View(invoice);
        }

        // Disable the legacy simulation; payment is confirmed by authenticated bank webhook only.
        [HttpPost, ValidateAntiForgeryToken]
        public IActionResult ProcessPayment() => StatusCode(410, "Luồng mô phỏng đã ngừng. Hãy mở hóa đơn và tạo QR thanh toán.");
        private IQueryable<Invoice> AccessibleInvoices(int residentId) =>
            _context.Invoices.Where(i => i.ResidentProfileId == residentId ||
                (i.UtilityReading != null && _context.ResidentProfiles.Any(r =>
                    r.Id == residentId && r.ApartmentId == i.UtilityReading.ApartmentId &&
                    (r.Status == "Đang ở" || r.Status == "Active"))));
        private async Task<ResidentProfile?> GetCurrentResidentAsync()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return null;

            return await _context.ResidentProfiles
                .Include(r => r.Apartment)
                .FirstOrDefaultAsync(r => r.UserId == userId);
        }
    }
}
