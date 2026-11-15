using DairyManagement.Core.Abstractions;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DairyManagement.Data.Operations;

/// <summary>Removes expired encrypted payment artifacts while retaining their non-sensitive audit metadata.</summary>
public sealed class BankPaymentArtifactRetentionWorker(
    IServiceScopeFactory scopes,
    ILogger<BankPaymentArtifactRetentionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(12));
        do
        {
            try { await RemoveExpiredAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) { logger.LogError(exception, "Expired bank-payment artifact cleanup failed; it will retry on the next run."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RemoveExpiredAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IBankPaymentArtifactStorage>();
        var expired = await db.BankPaymentArtifacts.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.DeletedAtUtc == null && x.ExpiresAtUtc <= DateTimeOffset.UtcNow)
            .Select(x => new { x.Id, x.TenantId, x.StorageKey }).ToListAsync(ct);
        foreach (var artifact in expired)
        {
            await storage.DeleteAsync(artifact.StorageKey, ct);
            if (await db.BankExportTemplateVersions.IgnoreQueryFilters().AnyAsync(x => x.TenantId == artifact.TenantId
                && x.EvidenceArtifactId == artifact.Id && x.IsVerified, ct))
            {
                await db.BankExportTemplateVersions.IgnoreQueryFilters().Where(x => x.TenantId == artifact.TenantId
                    && x.EvidenceArtifactId == artifact.Id)
                    .ExecuteUpdateAsync(update => update.SetProperty(x => x.IsVerified, false), ct);
            }
            var importIds = await db.BankPaymentResponseImports.IgnoreQueryFilters().Where(x => x.TenantId == artifact.TenantId
                && x.ArtifactId == artifact.Id).Select(x => x.Id).ToArrayAsync(ct);
            if (importIds.Length > 0)
                await db.BankPaymentResponseRows.IgnoreQueryFilters().Where(x => x.TenantId == artifact.TenantId && importIds.Contains(x.ImportId))
                    .ExecuteUpdateAsync(update => update.SetProperty(x => x.RawRowEncryptedJson, "[expired under artifact retention policy]"), ct);
            await db.BankPaymentArtifacts.IgnoreQueryFilters().Where(x => x.Id == artifact.Id && x.TenantId == artifact.TenantId && x.DeletedAtUtc == null)
                .ExecuteUpdateAsync(update => update.SetProperty(x => x.DeletedAtUtc, DateTimeOffset.UtcNow), ct);
        }
        if (expired.Count > 0) logger.LogInformation("Removed {Count} expired bank-payment artifacts.", expired.Count);
    }
}
