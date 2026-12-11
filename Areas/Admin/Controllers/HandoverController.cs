using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;
using QuanLyKTX.Services;

namespace QuanLyKTX.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public class HandoverController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        ViewBag.Rooms = new SelectList(await db.Apartments.OrderBy(x => x.ApartmentCode).ToListAsync(), "Id", "ApartmentCode");
        ViewBag.Assets = await db.RoomAssets.Include(x => x.Apartment).OrderBy(x => x.Apartment!.ApartmentCode)
            .ThenBy(x => x.Name).ToListAsync();
        ViewBag.CurrentResidences = await db.ResidenceHistories.Where(x => x.MovedOutAt == null)
            .Include(x => x.Apartment).Include(x => x.ResidenceContract).ThenInclude(x => x!.ResidentProfile)
            .ToListAsync();

        return View(await db.RoomHandovers.Include(x => x.ResidenceHistory).ThenInclude(x => x!.Apartment)
            .OrderByDescending(x => x.CreatedAt).ToListAsync());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> SaveAsset(int? id, RoomAsset input)
    {
        if (!ModelState.IsValid || !await db.Apartments.AnyAsync(x => x.Id == input.ApartmentId))
            return Failure("Vui lòng nhập phòng, tên tài sản, số lượng và tình trạng.");

        var asset = id.HasValue ? await db.RoomAssets.FindAsync(id.Value) : new RoomAsset();
        if (asset == null) return NotFound();
        asset.ApartmentId = input.ApartmentId;
        asset.Name = input.Name.Trim();
        asset.Quantity = input.Quantity;
        asset.Condition = input.Condition.Trim();
        if (asset.Id == 0) db.RoomAssets.Add(asset);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordMeters(int id, decimal electricity, decimal water)
    {
        if (!ModelState.IsValid || !ValidMeters(electricity, water)) return Failure("Chỉ số đồng hồ không hợp lệ.");
        var updated = await db.RoomHandovers.Where(x => x.Id == id && x.ConfirmedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.Electricity, electricity).SetProperty(x => x.Water, water)
                .SetProperty(x => x.ReadyAt, x => x.ReadyAt ?? DateTime.Now));
        return updated == 1 ? RedirectToAction(nameof(Index)) : Failure("Biên bản đã xác nhận hoặc không tồn tại.");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordCheckout(int historyId, decimal electricity, decimal water,
        string? condition, decimal compensation)
    {
        if (!ModelState.IsValid || !ValidMeters(electricity, water) || compensation is < 0 or > 999999999m ||
            decimal.Round(compensation, 2) != compensation || string.IsNullOrWhiteSpace(condition))
            return Failure("Cần ghi tình trạng tài sản, chỉ số hợp lệ và mức bồi thường hợp lệ.");

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var history = await db.ResidenceHistories.Include(x => x.ResidenceContract)
                .SingleOrDefaultAsync(x => x.Id == historyId && x.MovedOutAt == null);
            if (history?.ResidenceContract == null) return Failure("Không tìm thấy lượt cư trú đang mở.");
            var initial = await db.RoomHandovers.SingleOrDefaultAsync(x => x.ResidenceHistoryId == historyId && x.Kind == "CheckIn");
            if (initial?.Electricity is decimal initialE && electricity < initialE ||
                initial?.Water is decimal initialW && water < initialW)
                return Failure("Chỉ số trả phòng không được nhỏ hơn chỉ số nhận phòng.");
            if (await db.RoomHandovers.AnyAsync(x => x.ResidenceHistoryId == historyId && x.Kind == "CheckOut"))
                return Failure("Lượt cư trú đã có biên bản trả phòng.");

            var now = DateTime.Now;
            var admin = User.FindFirstValue(ClaimTypes.NameIdentifier);
            db.RoomHandovers.Add(new RoomHandover
            {
                ResidenceHistoryId = history.Id, Kind = "CheckOut", CreatedAt = now,
                Electricity = electricity, Water = water, RecordedBy = admin,
                AssetSnapshot = System.Text.Json.JsonSerializer.Serialize(new {
                    TaiSan = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(await HandoverRecords.Snapshot(db, history.ApartmentId)),
                    TinhTrang = condition.Trim() }),
                ReadyAt = now, ConfirmedAt = now, ConfirmedBy = admin
            });

            if (compensation > 0)
                db.Invoices.Add(new Invoice
                {
                    ResidentProfileId = history.ResidenceContract.ResidentProfileId,
                    InvoiceCode = $"BT-{history.Id}", TotalAmount = compensation,
                    Description = "Bồi thường tài sản theo biên bản trả phòng"
                });

            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 or 2601 or 2627 })
        {
            return Failure("Biên bản vừa thay đổi. Vui lòng kiểm tra lại.");
        }
    }

    private static bool ValidMeters(decimal e, decimal w) =>
        e is >= 0 and <= 999999999m && w is >= 0 and <= 999999999m && decimal.Round(e, 3) == e && decimal.Round(w, 3) == w;

    private IActionResult Failure(string error)
    {
        TempData["HandoverError"] = error;
        return RedirectToAction(nameof(Index));
    }
}
