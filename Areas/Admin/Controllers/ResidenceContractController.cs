using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public class ResidenceContractController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        var residents = await db.ResidentProfiles.Where(x => x.ApartmentId != null &&
                (x.Status == "Đang ở" || x.Status == "Active") &&
                !db.ResidenceContracts.Any(c => c.ResidentProfileId == x.Id && (c.Status == "Draft" || c.Status == "Active")))
            .OrderBy(x => x.FullName).ToListAsync();
        ViewBag.LegacyResidents = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(residents, "Id", "FullName");
        ViewBag.AvailableBeds = await db.Giuongs.Include(x => x.Phong).Where(x => x.TrangThai == "Trong").ToListAsync();
        return View(await db.ResidenceContracts.AsNoTracking().Include(x => x.Giuong).Include(x => x.ResidentProfile).Include(x => x.Apartment)
            .OrderByDescending(x => x.Id).ToListAsync());
    }

    public async Task<IActionResult> Print(int id)
    {
        var contract = await db.ResidenceContracts.Include(x => x.Giuong).Include(x => x.ResidentProfile).Include(x => x.Apartment)
            .SingleOrDefaultAsync(x => x.Id == id);
        return contract == null ? NotFound() : View("~/Views/Shared/ResidenceContractPrint.cshtml", contract);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordExisting(int residentId, string? number, DateOnly start, DateOnly end,
        DateTime signedAt, DateTime movedInAt, decimal monthlyPrice, decimal deposit, int? maGiuong)
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(number) || number.Trim().Length > 50 || start >= end ||
            end < DateOnly.FromDateTime(DateTime.Today) || signedAt == default || signedAt > DateTime.Now ||
            movedInAt == default || movedInAt < signedAt || movedInAt > DateTime.Now ||
            monthlyPrice is < 0 or > 999999999m || deposit is < 0 or > 999999999m ||
            decimal.Round(monthlyPrice, 2) != monthlyPrice || decimal.Round(deposit, 2) != deposit)
            return Failure("Nhập số hợp đồng, các mốc thực tế và mức tiền hợp lệ.");

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var resident = await db.ResidentProfiles.FindAsync(residentId);
            if (resident?.ApartmentId == null || resident.Status is not ("Đang ở" or "Active") ||
                await db.ResidenceContracts.AnyAsync(x => x.ResidentProfileId == residentId &&
                    (x.Status == "Draft" || x.Status == "Active")))
                return Failure("Sinh viên không đủ điều kiện ghi nhận hợp đồng cũ.");

            var bed = await QuanLyKTX.Services.BedAllocation.Reserve(db, resident.ApartmentId.Value, maGiuong, resident.Id);
            if (bed == null) return Failure("Chọn giường chưa phân đúng phòng. Phòng vượt sức chứa cần đối soát trước.");
            bed.TrangThai = "Het";
            var contract = new ResidenceContract
            {
                MaGiuong = bed.MaGiuong,
                ContractNumber = number.Trim(), ResidentProfileId = resident.Id, ApartmentId = resident.ApartmentId.Value,
                StartDate = start, EndDate = end, MonthlyPrice = monthlyPrice, Deposit = deposit,
                Status = "Active", SignedAt = signedAt, RecordedByUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
            };
            db.ResidenceContracts.Add(contract);
            db.ResidenceHistories.Add(new ResidenceHistory
            {
                ResidenceContract = contract, ApartmentId = contract.ApartmentId, MaGiuong = contract.MaGiuong, MovedInAt = movedInAt
            });
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 or 2601 or 2627 })
        {
            return Failure("Số hợp đồng đã được dùng hoặc dữ liệu vừa thay đổi.");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordSignature(int id)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var contract = await db.ResidenceContracts.Include(x => x.ResidentProfile).SingleOrDefaultAsync(x => x.Id == id);
            if (contract == null) return NotFound();

            var resident = contract.ResidentProfile!;
            if (contract.Status != "Draft" || resident.Status != "Chờ ký" || resident.ApartmentId != contract.ApartmentId)
                return Failure("Hợp đồng chưa đủ điều kiện ghi nhận ký.");

            if (contract.EndDate <= DateOnly.FromDateTime(DateTime.Today))
                return Failure("Kỳ lưu trú của hợp đồng đã kết thúc.");

            if (await db.ResidenceContracts.AnyAsync(x => x.ResidentProfileId == resident.Id && x.Status == "Active"))
                return Failure("Sinh viên đang có hợp đồng hiệu lực.");

            var now = DateTime.Now;
            var bed = contract.MaGiuong == null ? null : await db.Giuongs.FindAsync(contract.MaGiuong.Value);
            if (bed == null || bed.MaPhong != contract.ApartmentId || bed.TrangThai != "GiuCho")
                return Failure("Hợp đồng chưa được phân giường hợp lệ.");
            bed.TrangThai = "Het";
            contract.Status = "Active";
            contract.SignedAt = now;
            contract.RecordedByUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            resident.Status = "Đang ở";
            var history = new ResidenceHistory
            {
                ResidenceContract = contract,
                MaGiuong = contract.MaGiuong,
                ApartmentId = contract.ApartmentId,
                MovedInAt = now
            };
            db.ResidenceHistories.Add(history);
            await QuanLyKTX.Services.HandoverRecords.OpenCheckIn(db, history, contract.RecordedByUserId);

            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 or 2601 or 2627 })
        {
            return Failure("Hồ sơ vừa thay đổi. Vui lòng kiểm tra lại trạng thái hợp đồng.");
        }
    }

    private IActionResult Failure(string message)
    {
        TempData["ContractError"] = message;
        return RedirectToAction(nameof(Index));
    }
}
