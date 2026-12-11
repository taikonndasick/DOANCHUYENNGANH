using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Services;

public static class BedAllocation
{
    // Call within the caller's serializable transaction. The filtered unique
    // contract index remains the final guard against concurrent allocation.
    public static async Task<Giuong?> Reserve(ApplicationDbContext db, int roomId, int? bedId)
    {
        if (bedId == null) return null;
        var bed = await db.Giuongs.SingleOrDefaultAsync(x => x.MaGiuong == bedId && x.MaPhong == roomId && x.TrangThai == "Trong");
        if (bed == null || await db.ResidenceContracts.AnyAsync(x => x.MaGiuong == bedId &&
            (x.Status == "Draft" || x.Status == "Active"))) return null;
        bed.TrangThai = "GiuCho";
        return bed;
    }

    public static async Task Release(ApplicationDbContext db, int? bedId)
    {
        if (bedId is int id && await db.Giuongs.FindAsync(id) is { } bed)
            bed.TrangThai = "Trong";
    }

    public static async Task Synchronize(ApplicationDbContext db, Apartment room)
    {
        var beds = await db.Giuongs.Where(x => x.MaPhong == room.Id).OrderBy(x => x.MaGiuong).ToListAsync();
        if (beds.Count > room.MaxOccupancy)
        {
            var excess = beds.Skip(room.MaxOccupancy).ToList();
            var excessIds = excess.Select(b => b.MaGiuong).ToArray();
            if (excess.Any(x => x.TrangThai != "Trong") || await db.ResidenceContracts.AnyAsync(x =>
                x.MaGiuong != null && excessIds.Contains(x.MaGiuong.Value)) || await db.ResidenceHistories.AnyAsync(x =>
                x.MaGiuong != null && excessIds.Contains(x.MaGiuong.Value)))
                throw new InvalidOperationException("Không thể giảm sức chứa khi giường đã có hợp đồng hoặc lịch sử.");
            db.Giuongs.RemoveRange(excess);
        }
        var numbers = beds.Select(b => b.SoGiuong).ToHashSet();
        var next = 1;
        for (var i = beds.Count; i < room.MaxOccupancy; i++)
        {
            while (numbers.Contains(next.ToString())) next++;
            var number = (next++).ToString();
            numbers.Add(number);
            db.Giuongs.Add(new Giuong { MaPhong = room.Id, SoGiuong = number });
        }
    }
}
