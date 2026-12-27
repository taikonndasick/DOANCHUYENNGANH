using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class PaymentController : Controller
    {
        private readonly ApplicationDbContext _context;

        public PaymentController(ApplicationDbContext context)
        {
            _context = context;
        }

        public IActionResult Index(string? keyword)
        {
            var query = _context.Payments
                .Include(x => x.Invoice)
                    .ThenInclude(i => i.ResidentProfile)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                keyword = keyword.Trim();
                query = query.Where(x =>
                    x.PaymentMethod.Contains(keyword) ||
                    x.Status.Contains(keyword) ||
                    (x.TransferCode != null && x.TransferCode.Contains(keyword)) ||
                    (x.Invoice != null && x.Invoice.InvoiceCode.Contains(keyword)) ||
                    (x.Invoice != null && x.Invoice.ResidentProfile != null && x.Invoice.ResidentProfile.FullName.Contains(keyword)));
            }

            ViewBag.Keyword = keyword;
            var data = query.OrderByDescending(x => x.PaidAt).ToList();
            return View(data);
        }

        public IActionResult Create()
        {
            ViewBag.Invoices = new SelectList(_context.Invoices.ToList(), "Id", "InvoiceCode");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Payment model)
        {
            if (!ModelState.IsValid) {
                ViewBag.Invoices = new SelectList(_context.Invoices.ToList(), "Id", "InvoiceCode", model.InvoiceId);
                return View(model);
            }
            if (model.Status != "Success" || model.PaymentMethod != "Cash")
                return BadRequest("Chỉ ghi nhận tiền mặt đã thu tại quầy. Chuyển khoản được đối soát qua SePay.");
            await using var tx = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            await QuanLyKTX.Services.PaymentRules.Lock(_context, $"KTX:Invoice:{model.InvoiceId}");
            var invoice = await _context.Invoices.SingleOrDefaultAsync(x => x.Id == model.InvoiceId);
            if (invoice == null || invoice.Status != "Unpaid" || invoice.TotalAmount <= 0 ||
                await _context.Payments.AnyAsync(x => x.InvoiceId == model.InvoiceId && x.Status == "Success"))
                return Conflict("Hóa đơn không còn đủ điều kiện thu tiền hoặc đã được thanh toán.");
            if (invoice.RoomRegistrationRequestId.HasValue || invoice.UtilityReadingId.HasValue)
                return Conflict("Vui lòng ghi nhận tại màn hình chi tiết hóa đơn theo đúng nghiệp vụ.");
            await QuanLyKTX.Services.PaymentRules.Complete(_context, invoice);
            _context.Payments.Add(new Payment { InvoiceId = invoice.Id, Amount = invoice.TotalAmount,
                PaymentMethod = "Cash", Status = "Success", PaidAt = DateTime.Now });
            await _context.SaveChangesAsync();
            await tx.CommitAsync();
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Reconciliation(string? status, int page = 1)
        {
            page = Math.Max(1, page);
            var query = _context.GiaoDichDoiSoats.AsNoTracking().Include(x => x.ThanhToan).ThenInclude(x => x!.Invoice).AsQueryable();
            if (status is "CanDoiSoat" or "ThanhCong" or "BoQua") query = query.Where(x => x.TrangThai == status);
            ViewBag.Status = status;
            ViewBag.Page = page;
            return View(await query.OrderByDescending(x => x.Id).Skip((page - 1) * 50).Take(50).ToListAsync());
        }
        // GET: Admin/Payment/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var payment = await _context.Payments
                .Include(p => p.Invoice)
                .ThenInclude(i => i.ResidentProfile)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (payment == null) return NotFound();
            return View(payment);
        }

        // GET: Admin/Payment/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var payment = await _context.Payments.FindAsync(id);
            if (payment == null) return NotFound();

            return View(payment);
        }

        // POST: Admin/Payment/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(int id, Payment payment) => Conflict("Không sửa trực tiếp chứng từ thanh toán. Hãy đối soát tại hóa đơn.");
        // GET: Admin/Payment/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var payment = await _context.Payments
                .Include(p => p.Invoice)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (payment == null) return NotFound();
            return View(payment);
        }

        // POST: Admin/Payment/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteConfirmed(int id) => Conflict("Không xóa chứng từ thanh toán đã ghi nhận.");
    }
}