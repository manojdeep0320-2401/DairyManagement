using System.Data;
using System.Security.Cryptography;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed class MilkQualityConfigurationService(ApplicationDbContext db, ITenantContext tenantContext,
    ITenantMilkCollectionPermissionService permissions)
    : TenantOperationsServiceBase(db, tenantContext), IMilkQualityConfigurationService
{
    public async Task<IReadOnlyList<TenantQualityConfigurationDetails>> GetConfigurationHistoryAsync(CancellationToken ct)
    {
        var tenant = await RequireQualityViewAsync(ct);
        await EnsureLegacyDefaultAsync(tenant, RequireUserId(), ct);
        return await Db.TenantQualityConfigurations.AsNoTracking().Where(x => x.TenantId == tenant)
            .OrderByDescending(x => x.VersionNumber).Select(x => ToConfigurationDetails(x)).ToListAsync(ct);
    }

    public async Task<TenantQualityConfigurationDetails?> GetConfigurationForDateAsync(DateOnly businessDate, CancellationToken ct)
    {
        var tenant = await RequireQualityViewAsync(ct);
        await EnsureLegacyDefaultAsync(tenant, RequireUserId(), ct);
        var item = await Db.TenantQualityConfigurations.AsNoTracking().Where(x => x.TenantId == tenant && x.EffectiveFrom <= businessDate)
            .OrderByDescending(x => x.EffectiveFrom).ThenByDescending(x => x.VersionNumber).FirstOrDefaultAsync(ct);
        return item is null ? null : ToConfigurationDetails(item);
    }

    public async Task<TenantQualityConfigurationDetails> CreateConfigurationVersionAsync(TenantQualityConfigurationRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.QualityConfigure, ct);
        var actor = RequireUserId();
        if (request.EffectiveFrom == DateOnly.MinValue) throw new OperationalOperationException("Choose a real effective date for a new quality policy version.");
        await EnsureLegacyDefaultAsync(tenant, actor, ct);
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var latest = await Db.TenantQualityConfigurations.Where(x => x.TenantId == tenant)
            .OrderByDescending(x => x.VersionNumber).FirstAsync(ct);
        CheckVersion(request.ExpectedLatestRowVersion, latest.RowVersion);
        if (request.EffectiveFrom <= latest.EffectiveFrom)
            throw new OperationalOperationException("A new quality policy version must start after the latest version's effective date.");
        var item = new TenantQualityConfiguration
        {
            TenantId = tenant,
            VersionNumber = latest.VersionNumber + 1,
            EffectiveFrom = request.EffectiveFrom,
            QualityTestingRequired = request.QualityTestingRequired,
            CreatedBy = actor,
            IsSeededDefault = false
        };
        Touch(item);
        Db.TenantQualityConfigurations.Add(item);
        AddAudit(tenant, "TenantQualityConfiguration", item.Id, "PolicyVersionCreated", actor,
            $"Version {item.VersionNumber}; effective {item.EffectiveFrom:yyyy-MM-dd}; testing required: {item.QualityTestingRequired}.");
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToConfigurationDetails(item);
    }

    public async Task<IReadOnlyList<MilkQualityStandardDetails>> GetStandardsAsync(MilkType? milkType,
        MilkQualityStandardStatus? status, CancellationToken ct)
    {
        var tenant = await RequireQualityViewAsync(ct);
        var query = Db.MilkQualityStandards.AsNoTracking().Where(x => x.TenantId == tenant);
        if (milkType.HasValue) query = query.Where(x => x.MilkType == milkType.Value);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        return await query.OrderBy(x => x.MilkType).ThenByDescending(x => x.VersionNumber)
            .Select(x => ToStandardDetails(x)).ToListAsync(ct);
    }

    public async Task<MilkQualityStandardDetails?> GetStandardAsync(Guid standardId, CancellationToken ct)
    {
        var tenant = await RequireQualityViewAsync(ct);
        var item = await Db.MilkQualityStandards.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == standardId, ct);
        return item is null ? null : ToStandardDetails(item);
    }

    public async Task<MilkQualityStandardDetails?> GetEffectiveStandardAsync(MilkType milkType, DateOnly businessDate, CancellationToken ct)
    {
        var tenant = await RequireQualityViewAsync(ct);
        var item = await Db.MilkQualityStandards.AsNoTracking().Where(x => x.TenantId == tenant && x.MilkType == milkType
                && (x.Status == MilkQualityStandardStatus.Approved || x.Status == MilkQualityStandardStatus.Retired)
                && x.EffectiveFrom <= businessDate
                && (!x.EffectiveTo.HasValue || businessDate < x.EffectiveTo.Value))
            .SingleOrDefaultAsync(ct);
        return item is null ? null : ToStandardDetails(item);
    }

    public async Task<MilkQualityStandardDetails> CreateStandardDraftAsync(MilkQualityStandardRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.QualityStandardsManage, ct);
        var actor = RequireUserId();
        ValidateStandardRequest(request);
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var latestVersion = await Db.MilkQualityStandards.Where(x => x.TenantId == tenant && x.MilkType == request.MilkType)
            .Select(x => (int?)x.VersionNumber).MaxAsync(ct) ?? 0;
        var item = new MilkQualityStandard
        {
            TenantId = tenant,
            MilkType = request.MilkType,
            VersionNumber = latestVersion + 1,
            Status = MilkQualityStandardStatus.Draft,
            CreatedBy = actor,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        ApplyRequest(item, request);
        Touch(item);
        Db.MilkQualityStandards.Add(item);
        AddAudit(tenant, "MilkQualityStandard", item.Id, "DraftCreated", actor,
            $"{item.MilkType} quality standard version {item.VersionNumber}; effective {item.EffectiveFrom:yyyy-MM-dd}.");
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToStandardDetails(item);
    }

    public async Task<MilkQualityStandardDetails> UpdateStandardDraftAsync(Guid standardId, MilkQualityStandardRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.QualityStandardsManage, ct);
        var actor = RequireUserId();
        ValidateStandardRequest(request);
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var item = await Db.MilkQualityStandards.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == standardId, ct)
            ?? throw new OperationalOperationException("Quality standard not found in this dairy.");
        if (item.Status != MilkQualityStandardStatus.Draft) throw new OperationalOperationException("Approved quality standards are immutable. Create a new version instead.");
        if (item.MilkType != request.MilkType) throw new OperationalOperationException("Milk type cannot change after a standard draft is created.");
        CheckVersion(request.ExpectedRowVersion, item.RowVersion);
        ApplyRequest(item, request);
        Touch(item);
        AddAudit(tenant, "MilkQualityStandard", item.Id, "DraftUpdated", actor,
            $"Quality standard version {item.VersionNumber} updated; effective {item.EffectiveFrom:yyyy-MM-dd}.");
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToStandardDetails(item);
    }

    public async Task<MilkQualityStandardDetails> ApproveStandardAsync(Guid standardId,
        MilkQualityStandardApprovalRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.QualityStandardsApprove, ct);
        var actor = RequireUserId();
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var item = await Db.MilkQualityStandards.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == standardId, ct)
            ?? throw new OperationalOperationException("Quality standard not found in this dairy.");
        if (item.Status != MilkQualityStandardStatus.Draft) throw new OperationalOperationException("Only a draft quality standard can be approved.");
        CheckVersion(request.ExpectedRowVersion, item.RowVersion);
        var overlaps = await Db.MilkQualityStandards.AnyAsync(x => x.TenantId == tenant && x.MilkType == item.MilkType
            && x.Id != item.Id && (x.Status == MilkQualityStandardStatus.Approved || x.Status == MilkQualityStandardStatus.Retired)
            && (!x.EffectiveTo.HasValue || item.EffectiveFrom < x.EffectiveTo.Value)
            && (!item.EffectiveTo.HasValue || x.EffectiveFrom < item.EffectiveTo.Value), ct);
        if (overlaps) throw new OperationalOperationException("This approved period overlaps another approved standard for the same milk type. Retire or reschedule the other version first.");
        item.Status = MilkQualityStandardStatus.Approved;
        item.ApprovedBy = actor;
        item.ApprovedAtUtc = DateTimeOffset.UtcNow;
        Touch(item);
        AddAudit(tenant, "MilkQualityStandard", item.Id, "Approved", actor,
            $"{item.MilkType} standard version {item.VersionNumber}; effective [{item.EffectiveFrom:yyyy-MM-dd}, {(item.EffectiveTo?.ToString("yyyy-MM-dd") ?? "open")}).");
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToStandardDetails(item);
    }

    public async Task<MilkQualityStandardDetails> RetireStandardAsync(Guid standardId,
        RetireMilkQualityStandardRequest request, CancellationToken ct)
    {
        var tenant = await RequirePermissionAsync(TenantMilkCollectionPermission.QualityStandardsApprove, ct);
        var actor = RequireUserId();
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var item = await Db.MilkQualityStandards.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == standardId, ct)
            ?? throw new OperationalOperationException("Quality standard not found in this dairy.");
        if (item.Status != MilkQualityStandardStatus.Approved) throw new OperationalOperationException("Only an approved quality standard can be retired.");
        CheckVersion(request.ExpectedRowVersion, item.RowVersion);
        if (request.EffectiveTo <= item.EffectiveFrom) throw new OperationalOperationException("The retirement date must be after the standard start date.");
        if (item.EffectiveTo.HasValue && request.EffectiveTo >= item.EffectiveTo.Value)
            throw new OperationalOperationException("The retirement date must be earlier than the existing end date.");
        if (request.EffectiveTo <= await GetTenantBusinessDateAsync(tenant, ct))
            throw new OperationalOperationException("A standard cannot be retired retroactively. Choose a future business date to preserve historical decisions.");
        var overlapping = await Db.MilkQualityStandards.AnyAsync(x => x.TenantId == tenant && x.MilkType == item.MilkType
            && x.Id != item.Id && (x.Status == MilkQualityStandardStatus.Approved || x.Status == MilkQualityStandardStatus.Retired)
            && x.EffectiveFrom < request.EffectiveTo && (!x.EffectiveTo.HasValue || item.EffectiveFrom < x.EffectiveTo.Value), ct);
        if (overlapping) throw new OperationalOperationException("The retirement date would overlap another approved standard.");
        item.EffectiveTo = request.EffectiveTo;
        item.Status = MilkQualityStandardStatus.Retired;
        Touch(item);
        AddAudit(tenant, "MilkQualityStandard", item.Id, "Retired", actor,
            $"{item.MilkType} standard version {item.VersionNumber} ends on {request.EffectiveTo:yyyy-MM-dd} (exclusive).");
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToStandardDetails(item);
    }

    private async Task EnsureLegacyDefaultAsync(Guid tenant, string actor, CancellationToken ct)
    {
        if (await Db.TenantQualityConfigurations.AnyAsync(x => x.TenantId == tenant, ct)) return;
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await Db.TenantQualityConfigurations.AnyAsync(x => x.TenantId == tenant, ct))
        {
            var item = new TenantQualityConfiguration
            {
                TenantId = tenant, VersionNumber = 1, EffectiveFrom = DateOnly.MinValue,
                QualityTestingRequired = false, IsSeededDefault = true, CreatedBy = actor
            };
            Touch(item);
            Db.TenantQualityConfigurations.Add(item);
            AddAudit(tenant, "TenantQualityConfiguration", item.Id, "LegacyDefaultCreated", actor,
                "Quality testing is disabled for dates before the first explicit tenant policy version.");
            await Db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
    }

    private async Task<Guid> RequirePermissionAsync(TenantMilkCollectionPermission permission, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        if (TenantContext.IsOwner) return tenant;
        if (!TenantContext.IsManager || !await permissions.HasAsync(permission, ct))
            throw new UnauthorizedAccessException($"Owner access or the {permission} tenant permission is required.");
        return tenant;
    }

    private async Task<Guid> RequireQualityViewAsync(CancellationToken ct)
    {
        var tenant = RequireTenantId();
        if (TenantContext.IsOwner) return tenant;
        if (TenantContext.IsManager)
        {
            foreach (var permission in new[]
                     {
                         TenantMilkCollectionPermission.QualityView,
                         TenantMilkCollectionPermission.QualityConfigure,
                         TenantMilkCollectionPermission.QualityStandardsManage,
                         TenantMilkCollectionPermission.QualityStandardsApprove
                     })
                if (await permissions.HasAsync(permission, ct)) return tenant;
        }
        throw new UnauthorizedAccessException("Owner access or a quality-specific tenant permission is required.");
    }

    private async Task<DateOnly> GetTenantBusinessDateAsync(Guid tenant, CancellationToken ct)
    {
        var zoneId = await Db.TenantMilkCollectionSettings.AsNoTracking().Where(x => x.TenantId == tenant)
            .Select(x => x.TimeZoneId).SingleOrDefaultAsync(ct);
        var zone = string.IsNullOrWhiteSpace(zoneId) ? TimeZoneInfo.Utc : TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
    }

    private void CheckVersion(string expected, byte[] current)
    {
        if (string.IsNullOrWhiteSpace(expected)) throw new OperationalOperationException("Refresh the page and submit the current version token.", true);
        byte[] decoded;
        try { decoded = Convert.FromBase64String(expected); }
        catch (FormatException) { throw new OperationalOperationException("The version token is invalid. Refresh the page and try again.", true); }
        if (!CryptographicOperations.FixedTimeEquals(decoded, current))
            throw new OperationalOperationException("This quality record changed since you opened it. Refresh and review the latest version.", true);
    }

    private static void ValidateStandardRequest(MilkQualityStandardRequest request)
    {
        if (!Enum.IsDefined(request.MilkType)) throw new OperationalOperationException("Choose Cow or Buffalo milk.");
        if (request.EffectiveFrom == DateOnly.MinValue) throw new OperationalOperationException("Choose a valid effective start date.");
        if (request.EffectiveTo.HasValue && request.EffectiveFrom >= request.EffectiveTo.Value)
            throw new OperationalOperationException("The effective end date must be after the start date.");
        ValidateRange(request.MinimumFatPercentage, request.MaximumFatPercentage, "Fat");
        ValidateRange(request.MinimumSNFPercentage, request.MaximumSNFPercentage, "SNF");
        ValidateRange(request.MinimumTemperatureCelsius, request.MaximumTemperatureCelsius, "Temperature");
        ValidateRange(request.MinimumDensity, request.MaximumDensity, "Density");
        ValidateRange(request.MinimumAcidity, request.MaximumAcidity, "Acidity");
        ValidateLimit(request.MinimumFatPercentage, 0m, 100m, "Minimum Fat");
        ValidateLimit(request.MaximumFatPercentage, 0m, 100m, "Maximum Fat");
        ValidateLimit(request.MinimumSNFPercentage, 0m, 100m, "Minimum SNF");
        ValidateLimit(request.MaximumSNFPercentage, 0m, 100m, "Maximum SNF");
        ValidateLimit(request.MinimumTemperatureCelsius, -100m, 100m, "Minimum temperature");
        ValidateLimit(request.MaximumTemperatureCelsius, -100m, 100m, "Maximum temperature");
        ValidateLimit(request.MinimumDensity, 0.000001m, 999999999999m, "Minimum density");
        ValidateLimit(request.MaximumDensity, 0.000001m, 999999999999m, "Maximum density");
        ValidateLimit(request.MinimumAcidity, 0m, 999999999999m, "Minimum acidity");
        ValidateLimit(request.MaximumAcidity, 0m, 999999999999m, "Maximum acidity");
        if (request.MinimumDensity.HasValue || request.MaximumDensity.HasValue)
        {
            if (string.IsNullOrWhiteSpace(request.DensityUnit)) throw new OperationalOperationException("Specify the density unit when setting a density limit.");
        }
        else if (!string.IsNullOrWhiteSpace(request.DensityUnit)) throw new OperationalOperationException("A density unit requires at least one density limit.");
        if (request.MinimumAcidity.HasValue || request.MaximumAcidity.HasValue)
        {
            if (string.IsNullOrWhiteSpace(request.AcidityUnit) || string.IsNullOrWhiteSpace(request.AcidityMethod))
                throw new OperationalOperationException("Specify the acidity unit and test method when setting an acidity limit.");
        }
        else if (!string.IsNullOrWhiteSpace(request.AcidityUnit) || !string.IsNullOrWhiteSpace(request.AcidityMethod))
            throw new OperationalOperationException("Acidity unit and method require an acidity limit.");
        if (!request.MinimumFatPercentage.HasValue && !request.MaximumFatPercentage.HasValue
            && !request.MinimumSNFPercentage.HasValue && !request.MaximumSNFPercentage.HasValue
            && !request.MinimumTemperatureCelsius.HasValue && !request.MaximumTemperatureCelsius.HasValue
            && !request.MinimumDensity.HasValue && !request.MaximumDensity.HasValue
            && !request.MinimumAcidity.HasValue && !request.MaximumAcidity.HasValue)
            throw new OperationalOperationException("Set at least one quality limit. No universal threshold is prefilled.");
    }

    private static void ValidateRange(decimal? minimum, decimal? maximum, string name)
    {
        if (minimum.HasValue && maximum.HasValue && minimum.Value > maximum.Value)
            throw new OperationalOperationException($"Minimum {name} cannot exceed maximum {name}.");
    }

    private static void ValidateLimit(decimal? value, decimal minimum, decimal maximum, string name)
    {
        if (value.HasValue && (value.Value < minimum || value.Value > maximum))
            throw new OperationalOperationException($"{name} must be between {minimum} and {maximum} in its stated unit.");
    }

    private static void ApplyRequest(MilkQualityStandard item, MilkQualityStandardRequest request)
    {
        item.EffectiveFrom = request.EffectiveFrom;
        item.EffectiveTo = request.EffectiveTo;
        item.MinimumFatPercentage = request.MinimumFatPercentage;
        item.MaximumFatPercentage = request.MaximumFatPercentage;
        item.MinimumSNFPercentage = request.MinimumSNFPercentage;
        item.MaximumSNFPercentage = request.MaximumSNFPercentage;
        item.MinimumTemperatureCelsius = request.MinimumTemperatureCelsius;
        item.MaximumTemperatureCelsius = request.MaximumTemperatureCelsius;
        item.MinimumDensity = request.MinimumDensity;
        item.MaximumDensity = request.MaximumDensity;
        item.DensityUnit = CleanOptional(request.DensityUnit);
        item.MinimumAcidity = request.MinimumAcidity;
        item.MaximumAcidity = request.MaximumAcidity;
        item.AcidityUnit = CleanOptional(request.AcidityUnit);
        item.AcidityMethod = CleanOptional(request.AcidityMethod);
        item.Notes = CleanOptional(request.Notes);
    }

    private void Touch(TenantQualityConfiguration item)
    {
        if (!Db.Database.IsSqlServer()) item.RowVersion = NewVersion();
    }

    private void Touch(MilkQualityStandard item)
    {
        if (!Db.Database.IsSqlServer()) item.RowVersion = NewVersion();
    }

    private static byte[] NewVersion() => RandomNumberGenerator.GetBytes(8);

    private static TenantQualityConfigurationDetails ToConfigurationDetails(TenantQualityConfiguration x) =>
        new(x.Id, x.VersionNumber, x.EffectiveFrom, x.QualityTestingRequired, x.IsSeededDefault,
            x.CreatedAtUtc, x.CreatedBy, Convert.ToBase64String(x.RowVersion));

    private static MilkQualityStandardDetails ToStandardDetails(MilkQualityStandard x) => new(x.Id, x.MilkType,
        x.VersionNumber, x.EffectiveFrom, x.EffectiveTo, x.Status, x.MinimumFatPercentage, x.MaximumFatPercentage,
        x.MinimumSNFPercentage, x.MaximumSNFPercentage, x.MinimumTemperatureCelsius, x.MaximumTemperatureCelsius,
        x.MinimumDensity, x.MaximumDensity, x.DensityUnit, x.MinimumAcidity, x.MaximumAcidity, x.AcidityUnit,
        x.AcidityMethod, x.Notes, x.CreatedAtUtc, x.CreatedBy, x.ApprovedAtUtc, x.ApprovedBy,
        Convert.ToBase64String(x.RowVersion));
}
