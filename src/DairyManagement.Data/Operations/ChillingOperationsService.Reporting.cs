using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class ChillingOperationsService
{
    public async Task<IReadOnlyList<ChillingAlertDetails>> GetAlertsAsync(Guid? centreId, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.ChillingView, ct);
        if (centreId.HasValue) await EnsureCentreAccessAsync(tenant, centreId.Value, TenantMilkCollectionPermission.ChillingView, ct);
        var settings = await Db.TenantChillingSettings.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant, ct);
        var tanksQuery = Db.MilkStorageTanks.AsNoTracking().Where(x => x.TenantId == tenant && x.IsActive);
        if (centreId.HasValue) tanksQuery = tanksQuery.Where(x => x.ChillingCentreId == centreId.Value);
        else if (!TenantContext.IsOwner) tanksQuery = tanksQuery.Where(x => AccessibleCentreIds(tenant).Contains(x.ChillingCentreId));
        var tanks = await tanksQuery.OrderBy(x => x.ChillingCentreId).ThenBy(x => x.TankCode).ToListAsync(ct);
        var alerts = new List<ChillingAlertDetails>(); var now = DateTimeOffset.UtcNow;
        foreach (var tank in tanks)
        {
            var centre = await Db.ChillingCentres.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == tank.ChillingCentreId, ct);
            var reading = await Db.TankTemperatureReadings.AsNoTracking().Where(x => x.TenantId == tenant && x.TankId == tank.Id)
                .OrderByDescending(x => x.MeasuredAtUtc).ThenByDescending(x => x.Id).FirstOrDefaultAsync(ct);
            if (reading is null)
            {
                var lastActivity = await Db.MilkStockMovements.AsNoTracking().Where(x => x.TenantId == tenant && x.TankId == tank.Id)
                    .Select(x => (DateTimeOffset?)x.PostedAtUtc).MaxAsync(ct) ?? tank.CreatedAtUtc;
                if (settings?.MissingReadingAfterMinutes is int missingMinutes && lastActivity <= now.AddMinutes(-missingMinutes))
                    alerts.Add(new ChillingAlertDetails($"missing:{tank.Id}", "TemperatureMissing", "Warning", centre.Id,
                        centre.CentreCode, tank.Id, tank.TankCode, $"No tank temperature has been recorded; configured alert window is {missingMinutes} minutes.", now));
                continue;
            }
            var level = AlertLevel(reading.TemperatureCelsius, settings);
            if (level is "Warning" or "Critical")
                alerts.Add(new ChillingAlertDetails($"temperature:{reading.Id}", "TemperatureOutOfRange", level,
                    centre.Id, centre.CentreCode, tank.Id, tank.TankCode,
                    $"Latest reading is {reading.TemperatureCelsius:0.0}°C at {reading.MeasuredAtUtc:O}.", reading.MeasuredAtUtc));
            if (settings?.StaleReadingAfterMinutes is int staleMinutes && reading.MeasuredAtUtc < now.AddMinutes(-staleMinutes))
                alerts.Add(new ChillingAlertDetails($"stale:{tank.Id}", "TemperatureReadingStale", "Warning",
                    centre.Id, centre.CentreCode, tank.Id, tank.TankCode,
                    $"Latest reading is older than the configured {staleMinutes}-minute freshness window.", reading.MeasuredAtUtc));
        }
        var pending = await Db.MilkStockAdjustments.AsNoTracking().Where(x => x.TenantId == tenant && x.Status == ApprovalStatus.PendingApproval
            && (centreId == null || x.CentreId == centreId) && (TenantContext.IsOwner || AccessibleCentreIds(tenant).Contains(x.CentreId))).CountAsync(ct);
        var pendingTransfers = await Db.MilkTransfers.AsNoTracking().Where(x => x.TenantId == tenant
            && x.Status == MilkTransferStatus.PendingApproval
            && (centreId == null || x.SourceCentreId == centreId || x.DestinationCentreId == centreId)
            && (TenantContext.IsOwner || AccessibleCentreIds(tenant).Contains(x.SourceCentreId) || AccessibleCentreIds(tenant).Contains(x.DestinationCentreId)))
            .CountAsync(ct);
        foreach (var row in await Db.MilkTransfers.AsNoTracking().Where(x => x.TenantId == tenant && x.Status == MilkTransferStatus.DiscrepancyPending
            && (centreId == null || x.SourceCentreId == centreId || x.DestinationCentreId == centreId)
            && (TenantContext.IsOwner || AccessibleCentreIds(tenant).Contains(x.SourceCentreId) || AccessibleCentreIds(tenant).Contains(x.DestinationCentreId))).ToListAsync(ct))
        {
            var centre = await Db.ChillingCentres.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.Id == row.SourceCentreId, ct);
            alerts.Add(new ChillingAlertDetails($"transfer:{row.Id}", "TransferDiscrepancy", "Critical", centre.Id,
                centre.CentreCode, row.SourceTankId, null,
                $"Transfer {row.TransferNumber} has {row.DiscrepancyQuantityLitres:0.000} L pending shortage review.", row.ReceivedAtUtc ?? now));
        }
        if (pending + pendingTransfers > 0)
            alerts.Add(new ChillingAlertDetails("approvals:pending", "PendingApprovals", "Information",
                centreId ?? Guid.Empty, centreId.HasValue ? await Db.ChillingCentres.Where(x => x.TenantId == tenant && x.Id == centreId).Select(x => x.CentreCode).SingleAsync(ct) : "All",
                null, null, $"There are {pending + pendingTransfers} pending stock/transfer approvals.", now));
        return alerts.OrderByDescending(x => x.Severity == "Critical").ThenByDescending(x => x.DetectedAtUtc).ToArray();
    }

    public async Task<IReadOnlyList<ChillingCentreDashboard>> GetDashboardAsync(DateOnly businessDate, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.ChillingView, ct);
        var zone = await GetTenantTimeZoneAsync(tenant, ct); var start = ToUtc(businessDate, zone); var end = ToUtc(businessDate.AddDays(1), zone);
        var centresQuery = Db.ChillingCentres.AsNoTracking().Where(x => x.TenantId == tenant && x.IsActive);
        if (!TenantContext.IsOwner) centresQuery = centresQuery.Where(x => AccessibleCentreIds(tenant).Contains(x.Id));
        var centres = await centresQuery.OrderBy(x => x.CentreName).ToListAsync(ct);
        var alerts = await GetAlertsAsync(null, ct);
        var result = new List<ChillingCentreDashboard>(centres.Count);
        foreach (var centre in centres)
        {
            var tanks = await Db.MilkStorageTanks.AsNoTracking().Where(x => x.TenantId == tenant && x.ChillingCentreId == centre.Id).ToListAsync(ct);
            var tankIds = tanks.Select(x => x.Id).ToArray();
            var balances = new List<(decimal Usable, decimal Quarantined)>();
            foreach (var tank in tanks) { var balance = await GetTankBalanceAsync(tenant, tank.Id, ct); balances.Add((balance.Usable, balance.Quarantined)); }
            var receipts = Db.MilkReceipts.AsNoTracking().Where(x => x.TenantId == tenant && x.CentreId == centre.Id
                && x.Status == MilkReceiptStatus.Posted && x.ReceivedAtUtc >= start && x.ReceivedAtUtc < end);
            var received = await receipts.SumAsync(x => (decimal?)x.ReceivedQuantityLitres, ct) ?? 0m;
            var receiptIds = receipts.Select(x => x.Id);
            var accepted = await Db.MilkReceiptSources.AsNoTracking().Where(x => x.TenantId == tenant && receiptIds.Contains(x.ReceiptId))
                .SumAsync(x => (decimal?)x.AcceptedQuantityLitres, ct) ?? 0m;
            var held = await Db.MilkReceiptSources.AsNoTracking().Where(x => x.TenantId == tenant && receiptIds.Contains(x.ReceiptId))
                .SumAsync(x => (decimal?)x.HeldQuantityLitres, ct) ?? 0m;
            var rejected = await Db.MilkReceiptSources.AsNoTracking().Where(x => x.TenantId == tenant && receiptIds.Contains(x.ReceiptId))
                .SumAsync(x => (decimal?)x.RejectedQuantityLitres, ct) ?? 0m;
            var dispatched = await Db.MilkDispatches.AsNoTracking().Where(x => x.TenantId == tenant && x.CentreId == centre.Id
                && x.Status == MilkDispatchStatus.Posted && x.DispatchedAtUtc >= start && x.DispatchedAtUtc < end)
                .SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
            var wastage = await Db.MilkStockAdjustments.AsNoTracking().Where(x => x.TenantId == tenant && x.CentreId == centre.Id
                && x.Type == MilkStockAdjustmentType.Wastage && x.Status == ApprovalStatus.Approved && x.ApprovedAtUtc >= start && x.ApprovedAtUtc < end)
                .SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
            var transit = await Db.MilkStockMovements.AsNoTracking().Where(x => x.TenantId == tenant && x.CentreId == centre.Id
                && x.LocationType == MilkStockLocationType.InTransit)
                .SumAsync(x => x.QuantityInLitres - x.QuantityOutLitres, ct);
            var capacity = tanks.Where(x => x.IsActive).Sum(x => x.CapacityLitres); var total = balances.Sum(x => x.Usable + x.Quarantined);
            var centreAlerts = alerts.Count(x => x.CentreId == centre.Id
                && x.Type is "TemperatureOutOfRange" or "TemperatureReadingStale" or "TemperatureMissing");
            var pendingAdjustments = await Db.MilkStockAdjustments.CountAsync(x => x.TenantId == tenant && x.CentreId == centre.Id && x.Status == ApprovalStatus.PendingApproval, ct);
            var pendingTransfers = await Db.MilkTransfers.CountAsync(x => x.TenantId == tenant
                && (x.SourceCentreId == centre.Id || x.DestinationCentreId == centre.Id)
                && x.Status == MilkTransferStatus.PendingApproval, ct);
            var discrepancies = await Db.MilkTransfers.CountAsync(x => x.TenantId == tenant
                && (x.SourceCentreId == centre.Id || x.DestinationCentreId == centre.Id)
                && x.Status == MilkTransferStatus.DiscrepancyPending, ct);
            result.Add(new ChillingCentreDashboard(centre.Id, centre.CentreCode, centre.CentreName, received, accepted, held, rejected,
                balances.Sum(x => x.Usable), balances.Sum(x => x.Quarantined), transit, dispatched, wastage,
                capacity, total, capacity <= 0 ? 0m : decimal.Round(total / capacity * 100m, 2), centreAlerts,
                pendingAdjustments + pendingTransfers, discrepancies));
        }
        return result;
    }

    public async Task<IReadOnlyList<ChillingReportRow>> GetReportAsync(DateOnly from, DateOnly to, Guid? centreId, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.ReportsView, ct);
        if (from > to) throw new OperationalOperationException("Report start date must be on or before its end date.");
        if (to.DayNumber - from.DayNumber > 366) throw new OperationalOperationException("Chilling reports are limited to 367 days per request.");
        var centresQuery = Db.ChillingCentres.AsNoTracking().Where(x => x.TenantId == tenant);
        if (centreId.HasValue) { await EnsureCentreAccessAsync(tenant, centreId.Value, TenantMilkCollectionPermission.ReportsView, ct); centresQuery = centresQuery.Where(x => x.Id == centreId); }
        else if (!TenantContext.IsOwner) centresQuery = centresQuery.Where(x => AccessibleCentreIds(tenant).Contains(x.Id));
        var centres = await centresQuery.OrderBy(x => x.CentreName).ToListAsync(ct); var zone = await GetTenantTimeZoneAsync(tenant, ct);
        var rows = new List<ChillingReportRow>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            var end = ToUtc(date.AddDays(1), zone);
            foreach (var centre in centres)
            {
                var start = ToUtc(date, zone);
                var received = await Db.MilkReceipts.Where(x => x.TenantId == tenant && x.CentreId == centre.Id && x.Status == MilkReceiptStatus.Posted
                    && x.ReceivedAtUtc >= start && x.ReceivedAtUtc < end).SumAsync(x => (decimal?)x.ReceivedQuantityLitres, ct) ?? 0m;
                var dispatched = await Db.MilkDispatches.Where(x => x.TenantId == tenant && x.CentreId == centre.Id && x.Status == MilkDispatchStatus.Posted
                    && x.DispatchedAtUtc >= start && x.DispatchedAtUtc < end).SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
                var wastage = await Db.MilkStockAdjustments.Where(x => x.TenantId == tenant && x.CentreId == centre.Id && x.Type == MilkStockAdjustmentType.Wastage
                    && x.Status == ApprovalStatus.Approved && x.ApprovedAtUtc >= start && x.ApprovedAtUtc < end).SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
                var transferLoss = await Db.MilkTransfers.Where(x => x.TenantId == tenant && x.SourceCentreId == centre.Id
                    && x.Status == MilkTransferStatus.Received && x.DiscrepancyResolvedAtUtc >= start && x.DiscrepancyResolvedAtUtc < end)
                    .SumAsync(x => (decimal?)x.DiscrepancyQuantityLitres, ct) ?? 0m;
                var balances = await Db.MilkStockMovements.Where(x => x.TenantId == tenant && x.CentreId == centre.Id && x.LocationType == MilkStockLocationType.Tank
                    && x.PostedAtUtc < end).GroupBy(x => x.IsQuarantined)
                    .Select(g => new { IsQuarantined = g.Key, Quantity = g.Sum(x => x.QuantityInLitres - x.QuantityOutLitres) }).ToListAsync(ct);
                var usable = balances.Where(x => !x.IsQuarantined).Sum(x => x.Quantity);
                var quarantined = balances.Where(x => x.IsQuarantined).Sum(x => x.Quantity);
                var inTransit = await Db.MilkStockMovements.Where(x => x.TenantId == tenant && x.CentreId == centre.Id
                    && x.LocationType == MilkStockLocationType.InTransit && x.PostedAtUtc < end)
                    .SumAsync(x => x.QuantityInLitres - x.QuantityOutLitres, ct);
                rows.Add(new ChillingReportRow(date, centre.CentreCode, centre.CentreName, received, usable, quarantined,
                    dispatched, inTransit, wastage, transferLoss));
            }
        }
        return rows;
    }
}
