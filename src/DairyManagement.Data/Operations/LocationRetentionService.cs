using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DairyManagement.Data.Operations;

public interface ILocationRetentionService
{
    Task<int> ScrubExpiredGpsAsync(CancellationToken cancellationToken);
}

public sealed class LocationRetentionService(DbContextOptions<ApplicationDbContext> options) : ILocationRetentionService
{
    public async Task<int> ScrubExpiredGpsAsync(CancellationToken cancellationToken)
    {
        await using var db = new ApplicationDbContext(options, new RetentionSystemTenantContext());
        var now = DateTimeOffset.UtcNow;
        var total = 0;
        while (true)
        {
            var retentionCandidates =
                from collection in db.MilkCollections.IgnoreQueryFilters()
                join settings in db.TenantMilkCollectionSettings.IgnoreQueryFilters()
                    on collection.TenantId equals settings.TenantId
                let retentionDays = collection.LocationRetentionDays ?? settings.GpsRetentionDays
                where collection.Latitude.HasValue && retentionDays.HasValue
                select new { Collection = collection, RetentionDays = retentionDays.Value };
            var expired = db.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite"
                ? (await retentionCandidates.ToListAsync(cancellationToken))
                    .Where(x => x.Collection.ServerReceivedAtUtc.AddDays(x.RetentionDays) <= now)
                    .OrderBy(x => x.Collection.ServerReceivedAtUtc).Take(500).ToList()
                : await retentionCandidates.Where(x => x.Collection.ServerReceivedAtUtc.AddDays(x.RetentionDays) <= now)
                    .OrderBy(x => x.Collection.ServerReceivedAtUtc).Take(500).ToListAsync(cancellationToken);
            if (expired.Count == 0) break;
            foreach (var row in expired)
            {
                var collection = row.Collection;
                collection.LocationRetentionDays ??= row.RetentionDays;
                collection.Latitude = null;
                collection.Longitude = null;
                collection.LocationAccuracyMeters = null;
                collection.LocationCapturedAtUtc = null;
                collection.LocationCaptureStatus = GpsCaptureStatus.RetentionExpired;
                collection.LocationScrubbedAtUtc = now;
                db.MilkCollectionLocationScrubAudits.Add(new MilkCollectionLocationScrubAudit
                {
                    TenantId = collection.TenantId,
                    MilkCollectionId = collection.Id,
                    ScrubbedAtUtc = now,
                    RetentionDays = row.RetentionDays
                });
            }
            await db.SaveChangesAsync(cancellationToken);
            total += expired.Count;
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

public sealed class MilkCollectionLocationRetentionWorker(IServiceScopeFactory scopeFactory,
    ILogger<MilkCollectionLocationRetentionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var retention = scope.ServiceProvider.GetRequiredService<ILocationRetentionService>();
                var scrubbed = await retention.ScrubExpiredGpsAsync(stoppingToken);
                if (scrubbed > 0) logger.LogInformation("Scrubbed GPS data from {Count} expired milk collection records.", scrubbed);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) { logger.LogError(exception, "GPS retention sweep failed."); }

            try { await timer.WaitForNextTickAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
