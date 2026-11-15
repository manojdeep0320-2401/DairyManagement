using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DairyManagement.Data.Operations;

public interface IWorkerAttendanceLocationRetentionService
{
    Task<int> ScrubExpiredGpsAsync(CancellationToken cancellationToken);
}

public sealed class WorkerAttendanceLocationRetentionService(DbContextOptions<ApplicationDbContext> options)
    : IWorkerAttendanceLocationRetentionService
{
    public async Task<int> ScrubExpiredGpsAsync(CancellationToken cancellationToken)
    {
        await using var db = new ApplicationDbContext(options, new RetentionSystemTenantContext());
        var now = DateTimeOffset.UtcNow;
        var candidates =
            from evt in db.WorkerAttendanceEvents.IgnoreQueryFilters().AsNoTracking()
            join settingsRow in db.TenantWorkforceSettings.IgnoreQueryFilters().AsNoTracking() on evt.TenantId equals settingsRow.TenantId into settingsRows
            from settings in settingsRows.DefaultIfEmpty()
            where evt.Latitude.HasValue || evt.Longitude.HasValue || evt.AccuracyMeters.HasValue || evt.LocationCapturedAtUtc.HasValue
            select new { evt.Id, evt.TenantId, evt.ReceivedAtUtc, RetentionDays = settings == null ? 90 : settings.GpsRetentionDays };
        var total = 0;
        while (true)
        {
            var expired = db.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite"
                ? (await candidates.OrderBy(x => x.ReceivedAtUtc).ToListAsync(cancellationToken))
                    .Where(x => x.ReceivedAtUtc.AddDays(x.RetentionDays) <= now).Take(500).ToList()
                : await candidates.Where(x => x.ReceivedAtUtc.AddDays(x.RetentionDays) <= now)
                    .OrderBy(x => x.ReceivedAtUtc).Take(500).ToListAsync(cancellationToken);
            if (expired.Count == 0) break;

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            foreach (var item in expired)
            {
                var affected = await db.WorkerAttendanceEvents.IgnoreQueryFilters()
                    .Where(x => x.Id == item.Id && x.TenantId == item.TenantId)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(x => x.Latitude, (decimal?)null)
                        .SetProperty(x => x.Longitude, (decimal?)null)
                        .SetProperty(x => x.AccuracyMeters, (decimal?)null)
                        .SetProperty(x => x.LocationCapturedAtUtc, (DateTimeOffset?)null), cancellationToken);
                if (affected == 0) continue;
                db.WorkerAttendanceLocationScrubAudits.Add(new WorkerAttendanceLocationScrubAudit
                {
                    TenantId = item.TenantId,
                    AttendanceEventId = item.Id,
                    RetentionDays = item.RetentionDays,
                    ScrubbedAtUtc = now
                });
            }
            var count = db.ChangeTracker.Entries<WorkerAttendanceLocationScrubAudit>().Count(x => x.State == EntityState.Added);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            total += count;
        }
        return total;
    }

    private sealed class RetentionSystemTenantContext : ITenantContext
    {
        public string? UserId => null;
        public Guid? TenantId => null;
        public bool IsPlatformAdmin => true;
    }
}

public sealed class WorkerAttendanceLocationRetentionWorker(IServiceScopeFactory scopeFactory,
    ILogger<WorkerAttendanceLocationRetentionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var retention = scope.ServiceProvider.GetRequiredService<IWorkerAttendanceLocationRetentionService>();
                var count = await retention.ScrubExpiredGpsAsync(stoppingToken);
                if (count > 0) logger.LogInformation("Scrubbed location data from {Count} expired worker attendance events.", count);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) { logger.LogError(exception, "Worker attendance GPS retention sweep failed."); }

            try { await timer.WaitForNextTickAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
