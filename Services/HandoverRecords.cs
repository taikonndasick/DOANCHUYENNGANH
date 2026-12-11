using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Services;

public static class HandoverRecords
{
    public static async Task<string> Snapshot(ApplicationDbContext db, int apartmentId)
    {
        var assets = await db.RoomAssets.Where(x => x.ApartmentId == apartmentId)
            .OrderBy(x => x.Name).Select(x => new { x.Name, x.Quantity, x.Condition }).ToListAsync();
        return System.Text.Json.JsonSerializer.Serialize(assets);
    }

    public static async Task OpenCheckIn(ApplicationDbContext db, ResidenceHistory history, string? recordedBy)
    {
        db.RoomHandovers.Add(new RoomHandover
        {
            ResidenceHistory = history,
            Kind = "CheckIn",
            CreatedAt = history.MovedInAt,
            AssetSnapshot = await Snapshot(db, history.ApartmentId),
            RecordedBy = recordedBy
        });
    }
}
