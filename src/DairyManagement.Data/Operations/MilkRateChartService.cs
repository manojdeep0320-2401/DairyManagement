using System.Data;
using System.Security.Cryptography;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed class MilkRateChartService(
    ApplicationDbContext db,
    ITenantContext tenantContext,
    ITenantMilkCollectionPermissionService permissions,
    IMilkRateCalculator calculator)
    : TenantOperationsServiceBase(db, tenantContext), IRateChartService
{
    public async Task<TenantMilkPricingSettingsDetails?> GetSettingsAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var settings = await Db.TenantMilkPricingSettings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId, cancellationToken);
        return settings is null ? null : ToDetails(settings);
    }

    public async Task<TenantMilkPricingSettingsDetails> SaveSettingsAsync(TenantMilkPricingSettingsRequest request,
        CancellationToken cancellationToken)
    {
        EnsureManager();
        ValidateMethod(request.CowPricingMethod);
        ValidateMethod(request.BuffaloPricingMethod);
        if (request.AmountDecimalPlaces != 2 || request.RateDecimalPlaces != 2
            || request.MidpointRoundingMode != MidpointRounding.AwayFromZero)
            throw new OperationalOperationException("This dairy is configured to round rates and amounts to 2 decimals using midpoint AwayFromZero.");

        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        var settings = await Db.TenantMilkPricingSettings.SingleOrDefaultAsync(x => x.TenantId == tenantId, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (settings is null)
        {
            settings = new TenantMilkPricingSettings { TenantId = tenantId, UpdatedBy = actor };
            if (!Db.Database.IsSqlServer()) settings.RowVersion = InitialVersion();
            Db.TenantMilkPricingSettings.Add(settings);
        }
        else
        {
            CheckVersion(settings.RowVersion, request.ExpectedRowVersion);
            if (!Db.Database.IsSqlServer()) settings.RowVersion = RandomNumberGenerator.GetBytes(8);
        }

        settings.CowPricingMethod = request.CowPricingMethod;
        settings.BuffaloPricingMethod = request.BuffaloPricingMethod;
        settings.AmountDecimalPlaces = 2;
        settings.RateDecimalPlaces = 2;
        settings.MidpointRoundingMode = MidpointRounding.AwayFromZero;
        settings.UpdatedAtUtc = now;
        settings.UpdatedBy = actor;
        AddAudit(tenantId, "TenantMilkPricingSettings", settings.Id, "PricingSettingsSaved", actor,
            $"Cow: {settings.CowPricingMethod?.ToString() ?? "not configured"}; Buffalo: {settings.BuffaloPricingMethod?.ToString() ?? "not configured"}.");
        await Db.SaveChangesAsync(cancellationToken);
        return ToDetails(settings);
    }

    public async Task<MilkRateChartPage> SearchAsync(MilkType? milkType, MilkRateChartStatus? status, int page,
        int pageSize, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Db.MilkRateCharts.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (milkType.HasValue) query = query.Where(x => x.MilkType == milkType.Value);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.Include(x => x.Details).OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.ChartCode)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return new MilkRateChartPage(rows.Select(x => ToSummary(x, x.Details.Count)).ToList(), page, pageSize, total);
    }

    public async Task<MilkRateChartDetails?> GetAsync(Guid chartId, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var chart = await Db.MilkRateCharts.AsNoTracking().Include(x => x.Details)
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == chartId, cancellationToken);
        return chart is null ? null : ToDetails(chart);
    }

    public async Task<MilkRateChartDetails> CreateDraftAsync(SaveMilkRateChartRequest request,
        CancellationToken cancellationToken)
    {
        EnsureManager();
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        var settings = await GetRequiredSettingsAsync(tenantId, cancellationToken);
        ValidateChartRequest(request, settings);
        var code = NormalizeCode(request.ChartCode);
        if (await Db.MilkRateCharts.AnyAsync(x => x.TenantId == tenantId && x.ChartCode == code, cancellationToken))
            throw new OperationalOperationException("A rate chart with this code already exists in this dairy.");

        var now = DateTimeOffset.UtcNow;
        var chart = new MilkRateChart
        {
            TenantId = tenantId, ChartCode = code, ChartName = request.ChartName.Trim(),
            MilkType = request.MilkType, PricingMethod = request.PricingMethod,
            EffectiveFromUtc = request.EffectiveFromUtc.ToUniversalTime(),
            EffectiveToUtc = request.EffectiveToUtc?.ToUniversalTime(), Status = MilkRateChartStatus.Draft,
            VersionNumber = 1, CreatedAtUtc = now, UpdatedAtUtc = now, CreatedBy = actor, UpdatedBy = actor,
            RowVersion = InitialVersion()
        };
        chart.Details = request.Details.Select(x => ToEntity(x, tenantId, chart.Id, now)).ToList();
        await InTransactionAsync(async () =>
        {
            Db.MilkRateCharts.Add(chart);
            AddAudit(tenantId, "MilkRateChart", chart.Id, "DraftCreated", actor, $"{chart.ChartCode}; {chart.MilkType}; {chart.PricingMethod}.");
            await Db.SaveChangesAsync(cancellationToken);
        }, tenantId, cancellationToken);
        return ToDetails(chart);
    }

    public async Task<MilkRateChartDetails> UpdateDraftAsync(Guid chartId, SaveMilkRateChartRequest request,
        CancellationToken cancellationToken)
    {
        EnsureManager();
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        var settings = await GetRequiredSettingsAsync(tenantId, cancellationToken);
        ValidateChartRequest(request, settings);
        var chart = await Db.MilkRateCharts.Include(x => x.Details)
            .SingleOrDefaultAsync(x => x.Id == chartId && x.TenantId == tenantId, cancellationToken)
            ?? throw new OperationalOperationException("Rate chart not found.");
        if (chart.Status != MilkRateChartStatus.Draft)
            throw new OperationalOperationException("Only draft rate charts can be edited.");
        CheckVersion(chart.RowVersion, request.ExpectedRowVersion);
        var code = NormalizeCode(request.ChartCode);
        if (await Db.MilkRateCharts.AnyAsync(x => x.TenantId == tenantId && x.ChartCode == code && x.Id != chartId, cancellationToken))
            throw new OperationalOperationException("A rate chart with this code already exists in this dairy.");

        var now = DateTimeOffset.UtcNow;
        Db.MilkRateChartDetails.RemoveRange(chart.Details);
        chart.ChartCode = code;
        chart.ChartName = request.ChartName.Trim();
        chart.MilkType = request.MilkType;
        chart.PricingMethod = request.PricingMethod;
        chart.EffectiveFromUtc = request.EffectiveFromUtc.ToUniversalTime();
        chart.EffectiveToUtc = request.EffectiveToUtc?.ToUniversalTime();
        chart.UpdatedAtUtc = now;
        chart.UpdatedBy = actor;
        if (!Db.Database.IsSqlServer()) chart.RowVersion = RandomNumberGenerator.GetBytes(8);
        chart.Details = request.Details.Select(x => ToEntity(x, tenantId, chart.Id, now)).ToList();
        await InTransactionAsync(async () =>
        {
            AddAudit(tenantId, "MilkRateChart", chart.Id, "DraftUpdated", actor, $"{chart.ChartCode}; {chart.PricingMethod}.");
            await Db.SaveChangesAsync(cancellationToken);
        }, tenantId, cancellationToken);
        return ToDetails(chart);
    }

    public async Task<MilkRateChartDetails> DuplicateAsync(Guid chartId, string newChartCode, string newChartName,
        CancellationToken cancellationToken)
    {
        EnsureManager();
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        var source = await Db.MilkRateCharts.AsNoTracking().Include(x => x.Details)
            .SingleOrDefaultAsync(x => x.Id == chartId && x.TenantId == tenantId, cancellationToken)
            ?? throw new OperationalOperationException("Rate chart not found.");
        var code = NormalizeCode(newChartCode);
        if (string.IsNullOrWhiteSpace(newChartName) || newChartName.Trim().Length > 120)
            throw new OperationalOperationException("Enter a chart name up to 120 characters.");
        if (await Db.MilkRateCharts.AnyAsync(x => x.TenantId == tenantId && x.ChartCode == code, cancellationToken))
            throw new OperationalOperationException("A rate chart with this code already exists in this dairy.");

        var now = DateTimeOffset.UtcNow;
        var chart = new MilkRateChart
        {
            TenantId = tenantId, ChartCode = code, ChartName = newChartName.Trim(), MilkType = source.MilkType,
            PricingMethod = source.PricingMethod, EffectiveFromUtc = source.EffectiveFromUtc,
            EffectiveToUtc = source.EffectiveToUtc, Status = MilkRateChartStatus.Draft,
            VersionNumber = source.VersionNumber + 1, PreviousVersionId = source.Id,
            CreatedAtUtc = now, UpdatedAtUtc = now, CreatedBy = actor, UpdatedBy = actor,
            RowVersion = InitialVersion()
        };
        chart.Details = source.Details.Select(x => new MilkRateChartDetail
        {
            TenantId = tenantId, MilkRateChartId = chart.Id, SortOrder = x.SortOrder, FatValue = x.FatValue,
            FatFrom = x.FatFrom, FatTo = x.FatTo, FatUpperInclusive = x.FatUpperInclusive,
            SNFFrom = x.SNFFrom, SNFTo = x.SNFTo, SNFUpperInclusive = x.SNFUpperInclusive,
            RatePerLitre = x.RatePerLitre, CreatedAtUtc = now
        }).ToList();
        await InTransactionAsync(async () =>
        {
            var versionHistory = await VersionHistoryAsync(chartId, cancellationToken);
            chart.VersionNumber = versionHistory.Max(x => x.VersionNumber) + 1;
            Db.MilkRateCharts.Add(chart);
            AddAudit(tenantId, "MilkRateChart", chart.Id, "DraftDuplicated", actor, $"Copied {source.ChartCode} version {source.VersionNumber}.");
            await Db.SaveChangesAsync(cancellationToken);
        }, tenantId, cancellationToken);
        return ToDetails(chart);
    }

    public async Task<MilkRateChartDetails> ApproveAsync(Guid chartId, string expectedRowVersion,
        CancellationToken cancellationToken)
    {
        await EnsureCanApproveAsync(cancellationToken);
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        var chart = await Db.MilkRateCharts.Include(x => x.Details)
            .SingleOrDefaultAsync(x => x.Id == chartId && x.TenantId == tenantId, cancellationToken)
            ?? throw new OperationalOperationException("Rate chart not found.");
        if (chart.Status != MilkRateChartStatus.Draft)
            throw new OperationalOperationException("Only a draft rate chart can be approved.");
        CheckVersion(chart.RowVersion, expectedRowVersion);
        var settings = await GetRequiredSettingsAsync(tenantId, cancellationToken);
        ValidateChartRequest(ToRequest(chart), settings);
        chart.Status = MilkRateChartStatus.Approved;
        chart.ApprovedBy = actor;
        chart.ApprovedAtUtc = DateTimeOffset.UtcNow;
        chart.UpdatedBy = actor;
        chart.UpdatedAtUtc = DateTimeOffset.UtcNow;
        if (!Db.Database.IsSqlServer()) chart.RowVersion = RandomNumberGenerator.GetBytes(8);
        AddAudit(tenantId, "MilkRateChart", chart.Id, "Approved", actor, $"{chart.ChartCode}; effective {chart.EffectiveFromUtc:O}.");
        try { await Db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new OperationalOperationException("This chart changed in another session. Reload it and try again.", true); }
        return ToDetails(chart);
    }

    public async Task<MilkRateChartDetails> ActivateAsync(Guid chartId, string expectedRowVersion,
        CancellationToken cancellationToken)
    {
        await EnsureCanApproveAsync(cancellationToken);
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        var chart = await Db.MilkRateCharts.Include(x => x.Details)
            .SingleOrDefaultAsync(x => x.Id == chartId && x.TenantId == tenantId, cancellationToken)
            ?? throw new OperationalOperationException("Rate chart not found.");
        if (chart.Status != MilkRateChartStatus.Approved)
            throw new OperationalOperationException("Only an approved rate chart can be activated.");
        CheckVersion(chart.RowVersion, expectedRowVersion);
        var settings = await GetRequiredSettingsAsync(tenantId, cancellationToken);
        ValidateChartRequest(ToRequest(chart), settings);

        await InTransactionAsync(async () =>
        {
            await LockTenantPricingSettingsAsync(tenantId, cancellationToken);
            await EnsureNoEffectiveOverlapAsync(chart, cancellationToken);
            chart.Status = MilkRateChartStatus.Active;
            chart.ActivatedBy = actor;
            chart.ActivatedAtUtc = DateTimeOffset.UtcNow;
            chart.UpdatedBy = actor;
            chart.UpdatedAtUtc = DateTimeOffset.UtcNow;
            if (!Db.Database.IsSqlServer()) chart.RowVersion = RandomNumberGenerator.GetBytes(8);
            AddAudit(tenantId, "MilkRateChart", chart.Id, "Activated", actor,
                $"{chart.ChartCode}; from {chart.EffectiveFromUtc:O} to {chart.EffectiveToUtc?.ToString("O") ?? "open-ended"}.");
            try { await Db.SaveChangesAsync(cancellationToken); }
            catch (DbUpdateConcurrencyException) { throw new OperationalOperationException("This chart changed in another session. Reload it and try again.", true); }
        }, tenantId, cancellationToken);
        return ToDetails(chart);
    }

    public async Task<MilkRateChartDetails> RetireAsync(Guid chartId, DateTimeOffset effectiveToUtc,
        string expectedRowVersion, CancellationToken cancellationToken)
    {
        await EnsureCanApproveAsync(cancellationToken);
        var tenantId = RequireTenantId();
        var actor = RequireUserId();
        var chart = await Db.MilkRateCharts.Include(x => x.Details)
            .SingleOrDefaultAsync(x => x.Id == chartId && x.TenantId == tenantId, cancellationToken)
            ?? throw new OperationalOperationException("Rate chart not found.");
        if (chart.Status != MilkRateChartStatus.Active)
            throw new OperationalOperationException("Only an active rate chart can be retired.");
        CheckVersion(chart.RowVersion, expectedRowVersion);
        effectiveToUtc = effectiveToUtc.ToUniversalTime();
        if (effectiveToUtc <= chart.EffectiveFromUtc)
            throw new OperationalOperationException("Retirement time must be after the chart's effective start.");

        await InTransactionAsync(async () =>
        {
            await LockTenantPricingSettingsAsync(tenantId, cancellationToken);
            chart.Status = MilkRateChartStatus.Retired;
            chart.EffectiveToUtc = effectiveToUtc;
            chart.UpdatedBy = actor;
            chart.UpdatedAtUtc = DateTimeOffset.UtcNow;
            if (!Db.Database.IsSqlServer()) chart.RowVersion = RandomNumberGenerator.GetBytes(8);
            await EnsureNoEffectiveOverlapAsync(chart, cancellationToken);
            AddAudit(tenantId, "MilkRateChart", chart.Id, "Retired", actor, $"Effective through {effectiveToUtc:O} (exclusive).");
            try { await Db.SaveChangesAsync(cancellationToken); }
            catch (DbUpdateConcurrencyException) { throw new OperationalOperationException("This chart changed in another session. Reload it and try again.", true); }
        }, tenantId, cancellationToken);
        return ToDetails(chart);
    }

    public async Task<IReadOnlyList<MilkRateChartSummary>> VersionHistoryAsync(Guid chartId, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var chart = await Db.MilkRateCharts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == chartId && x.TenantId == tenantId, cancellationToken)
            ?? throw new OperationalOperationException("Rate chart not found.");
        var all = await Db.MilkRateCharts.AsNoTracking().Include(x => x.Details).Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.VersionNumber).ThenBy(x => x.CreatedAtUtc).ToListAsync(cancellationToken);
        var byId = all.ToDictionary(x => x.Id);
        var root = chart;
        var ancestors = new HashSet<Guid>();
        while (root.PreviousVersionId is Guid parentId && byId.TryGetValue(parentId, out var parent))
        {
            if (!ancestors.Add(root.Id)) throw new OperationalOperationException("The chart version chain contains a cycle.");
            root = parent;
        }
        var result = new List<MilkRateChartSummary>();
        var queue = new Queue<MilkRateChart>();
        queue.Enqueue(root);
        while (queue.TryDequeue(out var current))
        {
            result.Add(ToSummary(current, current.Details.Count));
            foreach (var child in all.Where(x => x.PreviousVersionId == current.Id)) queue.Enqueue(child);
        }
        return result;
    }

    public async Task<MilkRateChartVersionComparison> CompareVersionsAsync(Guid firstChartId, Guid secondChartId,
        CancellationToken cancellationToken)
    {
        if (firstChartId == secondChartId)
            throw new OperationalOperationException("Choose two different chart versions to compare.");

        var tenantId = RequireTenantId();
        var ids = new[] { firstChartId, secondChartId };
        var charts = await Db.MilkRateCharts.AsNoTracking().Include(x => x.Details)
            .Where(x => x.TenantId == tenantId && ids.Contains(x.Id))
            .ToListAsync(cancellationToken);
        if (charts.Count != 2)
            throw new OperationalOperationException("One or both rate charts were not found in this dairy.");

        var links = await Db.MilkRateCharts.AsNoTracking().Where(x => x.TenantId == tenantId)
            .Select(x => new { x.Id, x.PreviousVersionId }).ToListAsync(cancellationToken);
        var previousById = links.ToDictionary(x => x.Id, x => x.PreviousVersionId);
        Guid GetRoot(Guid id)
        {
            var visited = new HashSet<Guid>();
            while (previousById.TryGetValue(id, out var parentId) && parentId.HasValue)
            {
                if (!visited.Add(id)) throw new OperationalOperationException("The chart version chain contains a cycle.");
                id = parentId.Value;
            }
            return id;
        }

        if (GetRoot(firstChartId) != GetRoot(secondChartId))
            throw new OperationalOperationException("Only charts from the same version history can be compared.");

        var ordered = charts.OrderBy(x => x.VersionNumber).ThenBy(x => x.CreatedAtUtc).ToArray();
        return new MilkRateChartVersionComparison(ToDetails(ordered[0]), ToDetails(ordered[1]));
    }

    public async Task<IReadOnlyList<MilkPricingHistoryDetails>> PricingHistoryAsync(Guid collectionId,
        CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        if (!await Db.MilkCollections.AnyAsync(x => x.Id == collectionId && x.TenantId == tenantId, cancellationToken))
            throw new OperationalOperationException("Milk collection not found.");
        return await Db.MilkPricingHistories.AsNoTracking().Where(x => x.TenantId == tenantId && x.MilkCollectionId == collectionId)
            .OrderByDescending(x => x.CalculatedAtUtc).Select(x => new MilkPricingHistoryDetails(x.Id, x.MilkCollectionId,
                x.MilkRateChartId, x.MilkRateChartDetailId, x.PreviousPricingHistoryId, x.MilkType, x.PricingStatus,
                x.PricingAction, x.PricingTimestampUtc, x.AppliedQuantityLitres, x.AppliedFatPercentage,
                x.AppliedSNFPercentage, x.AppliedRatePerLitre, x.CalculatedAmount, x.PricingReason, x.CalculatedAtUtc, x.CalculatedBy))
            .ToListAsync(cancellationToken);
    }

    public async Task<MilkPricingResult> PreviewAsync(MilkPricingPreviewRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        if (!TenantContext.IsOwner && !TenantContext.IsManager)
            throw new UnauthorizedAccessException("Only dairy Owners and Managers can preview rate calculations.");
        return await calculator.CalculateAsync(tenantId, request.PricingTimestampUtc.ToUniversalTime(), request.MilkType,
            request.QuantityLitres, request.FatPercentage, request.SNFPercentage, cancellationToken);
    }

    private async Task EnsureCanApproveAsync(CancellationToken cancellationToken)
    {
        if (TenantContext.IsOwner) return;
        if (!TenantContext.IsManager || !await permissions.HasAsync(TenantMilkCollectionPermission.RateChartApprove, cancellationToken))
            throw new UnauthorizedAccessException("RateChart.Approve permission is required to approve, activate or retire charts.");
    }

    private void EnsureManager()
    {
        if (!TenantContext.IsOwner && !TenantContext.IsManager)
            throw new UnauthorizedAccessException("Only dairy Owners and Managers can manage rate charts.");
    }

    private async Task<TenantMilkPricingSettings> GetRequiredSettingsAsync(Guid tenantId, CancellationToken cancellationToken) =>
        await Db.TenantMilkPricingSettings.SingleOrDefaultAsync(x => x.TenantId == tenantId, cancellationToken)
        ?? throw new OperationalOperationException("Configure this dairy's Cow and Buffalo pricing methods before creating a rate chart.");

    private async Task EnsureNoEffectiveOverlapAsync(MilkRateChart chart, CancellationToken cancellationToken)
    {
        var overlaps = await Db.MilkRateCharts.AsNoTracking().AnyAsync(x => x.TenantId == chart.TenantId
            && x.MilkType == chart.MilkType && x.Id != chart.Id
            && (x.Status == MilkRateChartStatus.Active || x.Status == MilkRateChartStatus.Retired)
            && x.EffectiveFromUtc < (chart.EffectiveToUtc ?? DateTimeOffset.MaxValue)
            && chart.EffectiveFromUtc < (x.EffectiveToUtc ?? DateTimeOffset.MaxValue), cancellationToken);
        if (overlaps)
            throw new OperationalOperationException("Another active or retired chart overlaps this milk type's effective period. End the earlier chart at this chart's start first.");
    }

    private async Task LockTenantPricingSettingsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        if (Db.Database.IsSqlServer())
        {
            _ = await Db.TenantMilkPricingSettings.FromSqlInterpolated($"SELECT * FROM [dbo].[TenantMilkPricingSettings] WITH (UPDLOCK, HOLDLOCK) WHERE [TenantId] = {tenantId}")
                .IgnoreQueryFilters().SingleOrDefaultAsync(cancellationToken)
                ?? throw new OperationalOperationException("Configure the dairy pricing settings first.");
        }
        else
        {
            _ = await Db.TenantMilkPricingSettings.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId, cancellationToken)
                ?? throw new OperationalOperationException("Configure the dairy pricing settings first.");
        }
    }

    private async Task InTransactionAsync(Func<Task> action, Guid tenantId, CancellationToken cancellationToken)
    {
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (Db.Database.IsSqlServer()) await LockTenantPricingSettingsAsync(tenantId, cancellationToken);
        await action();
        await transaction.CommitAsync(cancellationToken);
    }

    private static void ValidateChartRequest(SaveMilkRateChartRequest request, TenantMilkPricingSettings settings)
    {
        if (!Enum.IsDefined(request.MilkType) || !Enum.IsDefined(request.PricingMethod))
            throw new OperationalOperationException("Choose a valid milk type and pricing method.");
        var selectedMethod = request.MilkType == MilkType.Cow ? settings.CowPricingMethod : settings.BuffaloPricingMethod;
        if (selectedMethod != request.PricingMethod)
            throw new OperationalOperationException("This chart's pricing method does not match the dairy's configured method for that milk type.");
        if (string.IsNullOrWhiteSpace(request.ChartCode) || request.ChartCode.Trim().Length > 40)
            throw new OperationalOperationException("Enter a chart code up to 40 characters.");
        if (string.IsNullOrWhiteSpace(request.ChartName) || request.ChartName.Trim().Length > 120)
            throw new OperationalOperationException("Enter a chart name up to 120 characters.");
        var from = request.EffectiveFromUtc.ToUniversalTime();
        var to = request.EffectiveToUtc?.ToUniversalTime();
        if (to.HasValue && to.Value <= from)
            throw new OperationalOperationException("The effective end must be later than the start. The end is exclusive.");
        if (request.Details is null || request.Details.Count == 0)
            throw new OperationalOperationException("Enter at least one rate.");
        if (request.Details.Any(x => x.RatePerLitre <= 0 || decimal.Round(x.RatePerLitre, 2, MidpointRounding.AwayFromZero) != x.RatePerLitre))
            throw new OperationalOperationException("Every rate must be positive and have at most two decimal places.");
        if (request.Details.Select(x => x.SortOrder).Distinct().Count() != request.Details.Count || request.Details.Any(x => x.SortOrder < 0))
            throw new OperationalOperationException("Rate row order must be unique and non-negative.");

        switch (request.PricingMethod)
        {
            case MilkPricingMethod.FixedRate:
                if (request.Details.Count != 1 || request.Details.Any(x => x.FatValue.HasValue || x.FatFrom.HasValue || x.FatTo.HasValue || x.SNFFrom.HasValue || x.SNFTo.HasValue))
                    throw new OperationalOperationException("A fixed-rate chart must contain exactly one rate and no Fat/SNF values.");
                break;
            case MilkPricingMethod.FatBased:
                if (request.Details.Any(x => !x.FatValue.HasValue || x.FatFrom.HasValue || x.FatTo.HasValue || x.SNFFrom.HasValue || x.SNFTo.HasValue
                    || x.FatUpperInclusive || x.SNFUpperInclusive || x.FatValue < 0 || x.FatValue > 100
                    || decimal.Round(x.FatValue.Value, 2) != x.FatValue.Value)
                    || request.Details.Select(x => x.FatValue).Distinct().Count() != request.Details.Count)
                    throw new OperationalOperationException("Fat-based charts require unique exact Fat values to two decimals and one rate per value.");
                break;
            case MilkPricingMethod.FatSnfMatrix:
                ValidateMatrix(request.Details);
                break;
        }
    }

    private static void ValidateMatrix(IReadOnlyList<MilkRateChartDetailRequest> details)
    {
        if (details.Any(x => x.FatValue.HasValue || !x.FatFrom.HasValue || !x.FatTo.HasValue || !x.SNFFrom.HasValue || !x.SNFTo.HasValue
            || x.FatFrom < 0 || x.FatTo > 100 || x.SNFFrom < 0 || x.SNFTo > 100
            || x.FatFrom >= x.FatTo || x.SNFFrom >= x.SNFTo
            || decimal.Round(x.FatFrom.Value, 2) != x.FatFrom || decimal.Round(x.FatTo.Value, 2) != x.FatTo
            || decimal.Round(x.SNFFrom.Value, 2) != x.SNFFrom || decimal.Round(x.SNFTo.Value, 2) != x.SNFTo))
            throw new OperationalOperationException("Matrix Fat/SNF ranges must be valid, within 0 to 100, and use two decimals.");

        var fatBands = details.Select(x => (From: x.FatFrom!.Value, To: x.FatTo!.Value)).Distinct().OrderBy(x => x.From).ToArray();
        var snfBands = details.Select(x => (From: x.SNFFrom!.Value, To: x.SNFTo!.Value)).Distinct().OrderBy(x => x.From).ToArray();
        EnsureNonOverlappingBands(fatBands, "Fat");
        EnsureNonOverlappingBands(snfBands, "SNF");
        var lastFat = fatBands[^1].To;
        var lastSnf = snfBands[^1].To;
        if (details.Any(x => x.FatUpperInclusive != (x.FatTo == lastFat) || x.SNFUpperInclusive != (x.SNFTo == lastSnf)))
            throw new OperationalOperationException("Only the final Fat and SNF bands may include their upper endpoint.");
        var cells = details.Select(x => (x.FatFrom, x.FatTo, x.SNFFrom, x.SNFTo)).ToHashSet();
        if (cells.Count != details.Count || cells.Count != fatBands.Length * snfBands.Length)
            throw new OperationalOperationException("Enter exactly one rate for every Fat/SNF matrix cell; duplicate or missing cells are not allowed.");
    }

    private static void EnsureNonOverlappingBands((decimal From, decimal To)[] bands, string label)
    {
        for (var i = 1; i < bands.Length; i++)
            if (bands[i - 1].To > bands[i].From)
                throw new OperationalOperationException($"{label} bands overlap. Use adjacent, non-overlapping ranges.");
    }

    private static MilkRateChartDetail ToEntity(MilkRateChartDetailRequest x, Guid tenantId, Guid chartId, DateTimeOffset now) => new()
    {
        TenantId = tenantId, MilkRateChartId = chartId, SortOrder = x.SortOrder, FatValue = x.FatValue,
        FatFrom = x.FatFrom, FatTo = x.FatTo, FatUpperInclusive = x.FatUpperInclusive,
        SNFFrom = x.SNFFrom, SNFTo = x.SNFTo, SNFUpperInclusive = x.SNFUpperInclusive,
        RatePerLitre = x.RatePerLitre, CreatedAtUtc = now
    };

    private static SaveMilkRateChartRequest ToRequest(MilkRateChart chart) => new(chart.ChartCode, chart.ChartName,
        chart.MilkType, chart.PricingMethod, chart.EffectiveFromUtc, chart.EffectiveToUtc,
        chart.Details.OrderBy(x => x.SortOrder).Select(x => new MilkRateChartDetailRequest(x.SortOrder, x.FatValue,
            x.FatFrom, x.FatTo, x.FatUpperInclusive, x.SNFFrom, x.SNFTo, x.SNFUpperInclusive, x.RatePerLitre)).ToList(),
        Convert.ToBase64String(chart.RowVersion));

    private static MilkRateChartDetails ToDetails(MilkRateChart x) => new(x.Id, x.TenantId, x.ChartCode, x.ChartName,
        x.MilkType, x.PricingMethod, x.EffectiveFromUtc, x.EffectiveToUtc, x.Status, x.VersionNumber, x.PreviousVersionId,
        x.ApprovedBy, x.ApprovedAtUtc, x.ActivatedBy, x.ActivatedAtUtc, x.CreatedAtUtc, x.CreatedBy,
        Convert.ToBase64String(x.RowVersion), x.Details.OrderBy(y => y.SortOrder).Select(y => new MilkRateChartDetailDetails(
            y.Id, y.SortOrder, y.FatValue, y.FatFrom, y.FatTo, y.FatUpperInclusive, y.SNFFrom, y.SNFTo,
            y.SNFUpperInclusive, y.RatePerLitre)).ToList());

    private static MilkRateChartSummary ToSummary(MilkRateChart x, int detailCount) => new(x.Id, x.ChartCode, x.ChartName,
        x.MilkType, x.PricingMethod, x.EffectiveFromUtc, x.EffectiveToUtc, x.Status, x.VersionNumber, x.PreviousVersionId,
        x.ApprovedBy, x.ApprovedAtUtc, x.ActivatedBy, x.ActivatedAtUtc, detailCount, Convert.ToBase64String(x.RowVersion));

    private static TenantMilkPricingSettingsDetails ToDetails(TenantMilkPricingSettings x) => new(x.TenantId,
        x.CowPricingMethod, x.BuffaloPricingMethod, x.AmountDecimalPlaces, x.RateDecimalPlaces, x.MidpointRoundingMode,
        x.UpdatedAtUtc, x.UpdatedBy, Convert.ToBase64String(x.RowVersion));

    private static string NormalizeCode(string code)
    {
        var normalized = code?.Trim().ToUpperInvariant() ?? "";
        if (normalized.Length is < 2 or > 40 || normalized.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_')))
            throw new OperationalOperationException("Chart code can contain 2–40 letters, numbers, hyphens or underscores.");
        return normalized;
    }

    private static byte[] InitialVersion() => RandomNumberGenerator.GetBytes(8);

    private static void CheckVersion(byte[] actual, string? supplied)
    {
        if (string.IsNullOrWhiteSpace(supplied))
            throw new OperationalOperationException("Reload the chart before saving because its concurrency token is missing.", true);
        byte[] parsed;
        try { parsed = Convert.FromBase64String(supplied); }
        catch (FormatException) { throw new OperationalOperationException("The chart concurrency token is invalid. Reload the chart.", true); }
        if (!CryptographicOperations.FixedTimeEquals(actual, parsed))
            throw new OperationalOperationException("This chart changed in another session. Reload it and try again.", true);
    }

    private static void ValidateMethod(MilkPricingMethod? method)
    {
        if (method.HasValue && !Enum.IsDefined(method.Value))
            throw new OperationalOperationException("Choose a valid pricing method.");
    }
}
