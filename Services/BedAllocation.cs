using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Services;

public static class BedAllocation
{
    public static IQueryable<ResidentProfile> Occupants(ApplicationDbContext db) =>
        db.ResidentProfiles.Where(x => x.ApartmentId != null &&
            (x.Status == "Đang ở" || x.Status == "Active" || x.Status == "Chờ ký" || x.Status == "Chờ thanh toán"));

    public static IQueryable<ResidentProfile> Unassigned(ApplicationDbContext db) =>
        Occupants(db).Where(r => !db.ResidenceContracts.Any(c => c.ResidentProfileId == r.Id &&
            c.ApartmentId == r.ApartmentId && c.MaGiuong != null &&
            (c.Status == "Active" || c.Status == "Draft")));

    public static IQueryable<Apartment> RoomsForAdmission(ApplicationDbContext db)
    {
        var unassigned = Unassigned(db);
        var occupants = Occupants(db);
        return db.Apartments.Where(r => r.Status != "Bảo trì" && r.Status != "Ngưng sử dụng" &&
            occupants.Count(x => x.ApartmentId == r.Id) < r.MaxOccupancy &&
            db.Giuongs.Count(b => b.MaPhong == r.Id && b.TrangThai == "Trong") >
                unassigned.Count(x => x.ApartmentId == r.Id) &&
            db.Giuongs.Any(b => b.MaPhong == r.Id && b.TrangThai == "Trong" &&
                (b.DaXacNhanTrong || !unassigned.Any(x => x.ApartmentId == r.Id))));
    }

    public static IQueryable<Giuong> AvailableBeds(ApplicationDbContext db)
    {
        var rooms = RoomsForAdmission(db);
        var unassigned = Unassigned(db);
        return db.Giuongs.Where(b => b.TrangThai == "Trong" && rooms.Any(r => r.Id == b.MaPhong) &&
            (b.DaXacNhanTrong || !unassigned.Any(x => x.ApartmentId == b.MaPhong)));
    }

    // The caller holds a serializable transaction through saving the bed and contract.
    // Existing occupants can confirm a bed within their own reserved capacity.
    public static async Task<Giuong?> Reserve(ApplicationDbContext db, int roomId, int? bedId, int? existingResidentId = null)
    {
        if (bedId == null) return null;
        if (existingResidentId is int residentId)
        {
            var unassigned = Unassigned(db);
            var occupants = Occupants(db);
            if (!await unassigned.AnyAsync(x => x.Id == residentId && x.ApartmentId == roomId) ||
                !await db.Apartments.AnyAsync(r => r.Id == roomId && occupants.Count(x => x.ApartmentId == roomId) <= r.MaxOccupancy))
                return null;
        }
        else if (!await AvailableBeds(db).AnyAsync(b => b.MaPhong == roomId && b.MaGiuong == bedId)) return null;

        var bed = await db.Giuongs.SingleOrDefaultAsync(x => x.MaGiuong == bedId && x.MaPhong == roomId && x.TrangThai == "Trong");
        if (bed == null || await db.ResidenceContracts.AnyAsync(x => x.MaGiuong == bedId &&
            (x.Status == "Draft" || x.Status == "Active"))) return null;
        bed.TrangThai = "GiuCho";
        bed.DaXacNhanTrong = false;
        return bed;
    }

    public static async Task Release(ApplicationDbContext db, int? bedId)
    {
        if (bedId is int id && await db.Giuongs.FindAsync(id) is { } bed)
        {
            bed.TrangThai = "Trong";
            bed.DaXacNhanTrong = true;
        }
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
