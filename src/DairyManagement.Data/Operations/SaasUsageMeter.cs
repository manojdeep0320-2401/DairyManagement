using System.Data;
using System.Text.Json;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace DairyManagement.Data.Operations;

/// <summary>Atomic, tenant-scoped usage accounting for optional SaaS API and private-file quotas.</summary>
public sealed class SaasUsageMeter(ApplicationDbContext db, IConfiguration configuration) : ISaasUsageMeter
{
    private const string ApiLimitCode = "API_REQUESTS_MONTHLY";
    private const string StorageLimitCode = "STORAGE_BYTES";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<bool> TryConsumeApiRequestAsync(Guid tenantId, CancellationToken ct)
    {
        var month = DateTimeOffset.UtcNow.ToString("yyyyMM", System.Globalization.CultureInfo.InvariantCulture);
        var counterCode = $"{ApiLimitCode}:{month}";
        await using var tx = await BeginTransactionAsync(ct);
        await AcquireLockAsync(tenantId, "API", ct);
        var limit = await GetActiveLimitAsync(tenantId, ApiLimitCode, ct);
        if (limit is null)
        {
            await CommitAsync(tx, ct);
            return true;
        }

        var counter = await db.TenantUsageCounters.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.LimitCode == counterCode, ct);
        var current = counter?.CurrentValue ?? 0;
        if (current >= limit.Value)
        {
            await CommitAsync(tx, ct);
            return false;
        }
        if (counter is null)
            db.TenantUsageCounters.Add(new TenantUsageCounter { TenantId = tenantId, LimitCode = counterCode,
                CurrentValue = current + 1, LimitValue = limit.Value, UpdatedAtUtc = DateTimeOffset.UtcNow });
        else
        {
            counter.CurrentValue = current + 1;
            counter.LimitValue = limit.Value;
            counter.UpdatedAtUtc = DateTimeOffset.UtcNow;
        }
        await db.SaveChangesAsync(ct);
        await CommitAsync(tx, ct);
        return true;
    }

    public async Task EnsureStorageBaselineAsync(Guid tenantId, CancellationToken ct)
    {
        await using var tx = await BeginTransactionAsync(ct);
        await AcquireLockAsync(tenantId, "STORAGE", ct);
        await EnsureStorageBaselinesCoreAsync(tenantId, ct);
        await CommitAsync(tx, ct);
    }

    public async Task<SaasStorageReservation> ReserveStorageAsync(Guid tenantId, string providerCode,
        string storageKey, long byteCount, CancellationToken ct)
    {
        if (byteCount < 0) throw new ArgumentOutOfRangeException(nameof(byteCount));
        providerCode = NormalizeProvider(providerCode);
        storageKey = NormalizeStorageKey(storageKey);
        if (!storageKey.StartsWith(tenantId.ToString("N") + "/", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Private storage keys must be scoped to their tenant.");

        await using var tx = await BeginTransactionAsync(ct);
        await AcquireLockAsync(tenantId, "STORAGE", ct);
        await EnsureStorageBaselinesCoreAsync(tenantId, ct);

        var artifact = await db.TenantStorageUsageArtifacts.IgnoreQueryFilters().SingleOrDefaultAsync(x =>
            x.TenantId == tenantId && x.ProviderCode == providerCode && x.StorageKey == storageKey, ct);
        var prior = artifact?.ByteCount ?? 0;
        var used = await db.TenantStorageUsageArtifacts.IgnoreQueryFilters().Where(x => x.TenantId == tenantId)
            .SumAsync(x => (long?)x.ByteCount, ct) ?? 0;
        var next = checked(used - prior + byteCount);
        var limit = await GetActiveLimitAsync(tenantId, StorageLimitCode, ct);
        if (limit is not null && next > limit.Value)
            throw new InvalidOperationException($"This dairy has reached its storage plan limit of {limit.Value} bytes.");

        if (artifact is null)
            db.TenantStorageUsageArtifacts.Add(new TenantStorageUsageArtifact { TenantId = tenantId,
                ProviderCode = providerCode, StorageKey = storageKey, ByteCount = byteCount, UpdatedAtUtc = DateTimeOffset.UtcNow });
        else
        {
            artifact.ByteCount = byteCount;
            artifact.UpdatedAtUtc = DateTimeOffset.UtcNow;
        }
        await SetStorageCounterAsync(tenantId, next, limit, ct);
        await db.SaveChangesAsync(ct);
        await CommitAsync(tx, ct);
        return new SaasStorageReservation(tenantId, providerCode, storageKey, prior, byteCount);
    }

    public async Task ReleaseStorageReservationAsync(SaasStorageReservation reservation, CancellationToken ct)
    {
        await using var tx = await BeginTransactionAsync(ct);
        await AcquireLockAsync(reservation.TenantId, "STORAGE", ct);
        var artifact = await db.TenantStorageUsageArtifacts.IgnoreQueryFilters().SingleOrDefaultAsync(x =>
            x.TenantId == reservation.TenantId && x.ProviderCode == reservation.ProviderCode
            && x.StorageKey == reservation.StorageKey, ct);
        if (artifact is not null && artifact.ByteCount == reservation.ReservedByteCount)
        {
            var usedBefore = await db.TenantStorageUsageArtifacts.IgnoreQueryFilters().Where(x => x.TenantId == reservation.TenantId)
                .SumAsync(x => (long?)x.ByteCount, ct) ?? 0;
            if (reservation.PreviousByteCount == 0) db.TenantStorageUsageArtifacts.Remove(artifact);
            else { artifact.ByteCount = reservation.PreviousByteCount; artifact.UpdatedAtUtc = DateTimeOffset.UtcNow; }
            var used = checked(Math.Max(0, usedBefore - reservation.ReservedByteCount) + reservation.PreviousByteCount);
            var limit = await GetActiveLimitAsync(reservation.TenantId, StorageLimitCode, ct);
            await SetStorageCounterAsync(reservation.TenantId, used, limit, ct);
            await db.SaveChangesAsync(ct);
        }
        await CommitAsync(tx, ct);
    }

    public async Task RemoveStorageArtifactAsync(Guid tenantId, string providerCode, string storageKey, CancellationToken ct)
    {
        providerCode = NormalizeProvider(providerCode);
        storageKey = NormalizeStorageKey(storageKey);
        await using var tx = await BeginTransactionAsync(ct);
        await AcquireLockAsync(tenantId, "STORAGE", ct);
        var artifact = await db.TenantStorageUsageArtifacts.IgnoreQueryFilters().SingleOrDefaultAsync(x =>
            x.TenantId == tenantId && x.ProviderCode == providerCode && x.StorageKey == storageKey, ct);
        if (artifact is not null)
        {
            var used = await db.TenantStorageUsageArtifacts.IgnoreQueryFilters().Where(x => x.TenantId == tenantId)
                .SumAsync(x => (long?)x.ByteCount, ct) ?? 0;
            used = Math.Max(0, used - artifact.ByteCount);
            db.TenantStorageUsageArtifacts.Remove(artifact);
            var limit = await GetActiveLimitAsync(tenantId, StorageLimitCode, ct);
            await SetStorageCounterAsync(tenantId, used, limit, ct);
            await db.SaveChangesAsync(ct);
        }
        await CommitAsync(tx, ct);
    }

    private async Task<long?> GetActiveLimitAsync(Guid tenantId, string code, CancellationToken ct)
    {
        var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking().Where(x => x.Id == tenantId)
            .Select(x => new { x.IsActive, x.SubscriptionEnforcementEnabled }).SingleOrDefaultAsync(ct);
        if (tenant is null || !tenant.IsActive || !tenant.SubscriptionEnforcementEnabled) return null;
        var now = DateTimeOffset.UtcNow;
        var rows = await db.TenantEntitlementSnapshots.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.TenantId == tenantId).ToListAsync(ct);
        var snapshot = rows.Where(x => x.EffectiveFromUtc <= now && (x.EffectiveToUtc is null || x.EffectiveToUtc > now))
            .OrderByDescending(x => x.EffectiveFromUtc).FirstOrDefault();
        if (snapshot is null) return null;
        var limits = JsonSerializer.Deserialize<Dictionary<string, long>>(snapshot.LimitSnapshotJson, JsonOptions);
        if (limits is null) throw new InvalidOperationException("The active plan limit snapshot is invalid.");
        return limits.TryGetValue(code, out var value) ? value : null;
    }

    private async Task SetStorageCounterAsync(Guid tenantId, long used, long? limit, CancellationToken ct)
    {
        var counter = await db.TenantUsageCounters.IgnoreQueryFilters().SingleOrDefaultAsync(x =>
            x.TenantId == tenantId && x.LimitCode == StorageLimitCode, ct);
        if (counter is null) db.TenantUsageCounters.Add(new TenantUsageCounter { TenantId = tenantId,
            LimitCode = StorageLimitCode, CurrentValue = used, LimitValue = limit ?? long.MaxValue, UpdatedAtUtc = DateTimeOffset.UtcNow });
        else { counter.CurrentValue = used; counter.LimitValue = limit ?? long.MaxValue; counter.UpdatedAtUtc = DateTimeOffset.UtcNow; }
    }

    private async Task EnsureStorageBaselinesCoreAsync(Guid tenantId, CancellationToken ct)
    {
        foreach (var (provider, root) in StorageRoots())
        {
            var baseline = await db.TenantStorageUsageBaselines.IgnoreQueryFilters().AnyAsync(x =>
                x.TenantId == tenantId && x.ProviderCode == provider, ct);
            if (baseline) continue;
            var tenantFolder = Path.Combine(root, tenantId.ToString("N"));
            if (Directory.Exists(tenantFolder))
            {
                var knownKeys = await db.TenantStorageUsageArtifacts.IgnoreQueryFilters().Where(x =>
                    x.TenantId == tenantId && x.ProviderCode == provider).Select(x => x.StorageKey).ToListAsync(ct);
                var known = knownKeys.ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var file in Directory.EnumerateFiles(tenantFolder, "*", SearchOption.AllDirectories))
                {
                    ct.ThrowIfCancellationRequested();
                    if (Path.GetFileName(file).Contains(".tmp-", StringComparison.OrdinalIgnoreCase)) continue;
                    var key = Path.GetRelativePath(root, file).Replace('\\', '/');
                    if (!known.Add(key)) continue;
                    db.TenantStorageUsageArtifacts.Add(new TenantStorageUsageArtifact { TenantId = tenantId,
                        ProviderCode = provider, StorageKey = key, ByteCount = new FileInfo(file).Length, UpdatedAtUtc = DateTimeOffset.UtcNow });
                }
            }
            db.TenantStorageUsageBaselines.Add(new TenantStorageUsageBaseline { TenantId = tenantId,
                ProviderCode = provider, ReconciledAtUtc = DateTimeOffset.UtcNow });
        }
        await db.SaveChangesAsync(ct);
    }

    private IEnumerable<(string Provider, string Root)> StorageRoots()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        yield return ("DISTRIBUTION", FullRoot(configuration["Distribution:ArtifactStorageRoot"], Path.Combine(local, "DairyManagement", "distribution-artifacts")));
        yield return ("BANK_PAYMENT", FullRoot(configuration["BankPayments:ArtifactStorageRoot"], Path.Combine(local, "DairyManagement", "bank-payment-artifacts")));
        yield return ("LIVESTOCK", FullRoot(configuration["Livestock:ArtifactStorageRoot"], Path.Combine(local, "DairyManagement", "livestock-artifacts")));
        yield return ("EXPENSE", FullRoot(configuration["Expenses:DocumentStorageRoot"], Path.Combine(local, "DairyManagement", "expense-documents")));
        yield return ("FARMER_PORTAL", FullRoot(configuration["FarmerPortal:SlipStoragePath"], Path.Combine(local, "DairyManagement", "farmer-slips")));
    }

    private static string FullRoot(string? configured, string fallback) => Path.GetFullPath(string.IsNullOrWhiteSpace(configured) ? fallback : configured);

    private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction?> BeginTransactionAsync(CancellationToken ct)
        => db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct)
            : null;

    private Task CommitAsync(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? tx, CancellationToken ct)
        => tx is null ? Task.CompletedTask : tx.CommitAsync(ct);

    private async Task AcquireLockAsync(Guid tenantId, string category, CancellationToken ct)
    {
        if (!string.Equals(db.Database.ProviderName, "Microsoft.EntityFrameworkCore.SqlServer", StringComparison.Ordinal)) return;
        var resource = $"DairyManagement:SaasUsage:{tenantId:N}:{category}";
        await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @result int; EXEC @result = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000; IF @result < 0 THROW 50001, 'Unable to acquire SaaS usage lock', 1;", ct);
    }

    private static string NormalizeProvider(string value)
    {
        var provider = value.Trim().ToUpperInvariant();
        if (provider.Length is < 1 or > 32 || provider.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
            throw new InvalidOperationException("Invalid private storage provider code.");
        return provider;
    }

    private static string NormalizeStorageKey(string value)
    {
        var key = value.Trim().Replace('\\', '/');
        if (key.Length is < 1 or > 512 || key.StartsWith('/') || key.Contains(':')
            || key.Split('/').Any(x => x is "" or "." or ".."))
            throw new InvalidOperationException("Invalid private storage key.");
        return key;
    }
}
