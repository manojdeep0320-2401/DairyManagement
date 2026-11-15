using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DairyManagement.Data.Operations;

public sealed class FarmerPortalOutboxWorker(IServiceScopeFactory scopes, ILogger<FarmerPortalOutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try { await ProcessBatchAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Farmer portal notification outbox processing failed."); }
        }
    }

    private async Task ProcessBatchAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var writeScope = scope.ServiceProvider.GetRequiredService<IFarmerPortalTenantWriteScope>();
        var events = await db.FarmerPortalOutboxEvents.IgnoreQueryFilters().Where(x => x.ProcessedAtUtc == null)
            .OrderBy(x => x.CreatedAtUtc).Take(50).ToListAsync(ct);
        foreach (var item in events)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            using (writeScope.Enter(item.TenantId))
            {
                var members = await db.FarmerPortalMemberships.IgnoreQueryFilters().AsNoTracking().Where(x =>
                    x.TenantId == item.TenantId && x.FarmerId == item.FarmerId && x.IsActive
                    && x.Status == FarmerPortalMembershipStatus.Verified).ToListAsync(ct);
                foreach (var membership in members)
                {
                    var already = await db.FarmerPortalNotifications.IgnoreQueryFilters().AnyAsync(x =>
                        x.OutboxEventId == item.Id && x.MembershipId == membership.Id, ct);
                    if (already) continue;
                    var preference = await db.FarmerPortalNotificationPreferences.IgnoreQueryFilters().AsNoTracking()
                        .SingleOrDefaultAsync(x => x.TenantId == item.TenantId && x.MembershipId == membership.Id && x.Type == item.Type, ct);
                    if (preference is { InAppEnabled: false }) continue;
                    if (item.Type == FarmerPortalNotificationType.LivestockHealthAlert)
                    {
                        var alertType = await db.AnimalHealthAlerts.IgnoreQueryFilters().AsNoTracking()
                            .Where(x => x.TenantId == item.TenantId && x.FarmerId == item.FarmerId && x.Id == item.SourceRecordId)
                            .Select(x => (AnimalHealthAlertType?)x.Type).SingleOrDefaultAsync(ct);
                        var identityUserId = await db.FarmerPortalAccounts.IgnoreQueryFilters().AsNoTracking()
                            .Where(x => x.Id == membership.PortalAccountId && x.IsActive).Select(x => x.IdentityUserId).SingleOrDefaultAsync(ct);
                        if (alertType.HasValue && identityUserId is not null)
                        {
                            var healthPreference = await db.AnimalHealthNotificationPreferences.IgnoreQueryFilters().AsNoTracking()
                                .SingleOrDefaultAsync(x => x.TenantId == item.TenantId && x.UserId == identityUserId && x.AlertType == alertType.Value, ct);
                            if (healthPreference is { IsEnabled: false }) continue;
                        }
                    }
                    db.FarmerPortalNotifications.Add(new FarmerPortalNotification
                    {
                        TenantId = item.TenantId, FarmerId = item.FarmerId, MembershipId = membership.Id,
                        PortalAccountId = membership.PortalAccountId, OutboxEventId = item.Id, Type = item.Type,
                        TitleResourceKey = $"FarmerPortal.Notification.{item.Type}.Title",
                        BodyResourceKey = $"FarmerPortal.Notification.{item.Type}.Body", CreatedAtUtc = item.CreatedAtUtc
                    });
                }
                item.Attempts++;
                item.ProcessedAtUtc = DateTimeOffset.UtcNow;
                item.LastError = null;
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            db.ChangeTracker.Clear();
        }
    }
}
