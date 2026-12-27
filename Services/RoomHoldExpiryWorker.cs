using System.Data;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Data;
using QuanLyKTX.Models;

namespace QuanLyKTX.Services;

public sealed class RoomHoldExpiryWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<RoomHoldExpiryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try
            {
                await ExpireHolds(stoppingToken);
                await using var alertScope = scopeFactory.CreateAsyncScope();
                await SmartAlerts.RefreshOverdue(alertScope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Không thể xử lý các yêu cầu giữ chỗ quá hạn.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ExpireHolds(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var now = DateTime.Now;
        var confirmationDeadline = now.AddHours(-48);
        await db.RoomHandovers.Where(x => x.Kind == "CheckIn" &&
                x.ConfirmedAt == null && x.ReadyAt <= confirmationDeadline)
            .ExecuteUpdateAsync(set => set
                .SetProperty(x => x.ConfirmedAt, now)
                .SetProperty(x => x.ConfirmedBy, RoomHandover.SystemConfirmation)
                .SetProperty(x => x.StudentCondition, "Mặc định theo biên bản sau 48 giờ."), cancellationToken);

        var expiredIds = await db.Invoices
            .Where(x => x.RoomRegistrationRequestId != null && x.Status == "Unpaid" && x.DueDate <= now)
            .Select(x => x.Id).ToListAsync(cancellationToken);

        foreach (var id in expiredIds)
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            await PaymentRules.Lock(db, $"KTX:Invoice:{id}", cancellationToken);
            var invoice = await db.Invoices
                .Include(x => x.ResidentProfile).ThenInclude(r => r!.Apartment)
                .Include(x => x.RoomRegistrationRequest)
                .SingleOrDefaultAsync(x => x.Id == id && x.Status == "Unpaid" && x.DueDate <= now, cancellationToken);
            if (invoice?.RoomRegistrationRequest == null) continue;

            invoice.Status = "Cancelled";
            invoice.RoomRegistrationRequest.Status = "Hết hạn";
            var contract = await db.ResidenceContracts.SingleOrDefaultAsync(x =>
                x.RoomRegistrationRequestId == invoice.RoomRegistrationRequestId && x.Status == "Draft", cancellationToken);
            if (contract != null)
            {
                contract.Status = "Cancelled";
                await BedAllocation.Release(db, contract.MaGiuong);
            }
            var resident = invoice.ResidentProfile;
            if (resident?.Status == "Chờ thanh toán" && resident.Apartment is { } room)
            {
                resident.ApartmentId = null;
                resident.Status = "Chờ đăng ký phòng";
                room.CurrentOccupancy = await db.ResidentProfiles.CountAsync(x => x.Id != resident.Id && x.ApartmentId == room.Id &&
                    (x.Status == "Đang ở" || x.Status == "Active" || x.Status == "Chờ thanh toán" || x.Status == "Chờ ký"), cancellationToken);
                if (room.Status is not ("Bảo trì" or "Ngưng sử dụng"))
                    room.Status = room.CurrentOccupancy >= room.MaxOccupancy ? "Đã đầy" : "Còn chỗ";
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
    }
}
