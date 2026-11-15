using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace DairyManagement.Data.Operations;

public abstract class TenantOperationsServiceBase(ApplicationDbContext db, ITenantContext tenantContext,
    ISecurityComplianceService? securityCompliance = null)
{
    protected ApplicationDbContext Db { get; } = db;
    protected ITenantContext TenantContext { get; } = tenantContext;

    protected Task RecordSecuritySignalAsync(string eventCode, Guid tenantId, string actorId,
        SecuritySeverity severity, string subjectIdentifier, CancellationToken ct)
        => securityCompliance?.RecordSecurityEventAsync(new RecordSecurityEventCommand(tenantId, actorId,
            eventCode, "Succeeded", severity, subjectIdentifier), ct) ?? Task.CompletedTask;

    protected Guid RequireTenantId()
    {
        if (TenantContext.IsPlatformAdmin || !TenantContext.TenantId.HasValue)
            throw new UnauthorizedAccessException("A dairy tenant is required to access operational records.");
        return TenantContext.TenantId.Value;
    }

    protected string RequireUserId() => TenantContext.UserId
        ?? throw new UnauthorizedAccessException("An authenticated user is required for this operation.");

    protected void AddAudit(Guid tenantId, string entityType, Guid entityId, string action, string actorId, string? details = null)
    {
        Db.OperationalAuditLogs.Add(new OperationalAuditLog
        {
            TenantId = tenantId,
            EntityType = entityType,
            EntityId = entityId,
            ActionName = action,
            PerformedBy = actorId,
            Timestamp = DateTimeOffset.UtcNow,
            Details = details
        });
        // Keep the existing module history intact while writing a safe central event in the
        // same DbContext transaction. Never copy free-form module details into the central log.
        var auditEvent = new AuditEvent
        {
            TenantId = tenantId,
            ActorUserId = actorId,
            ActorType = "User",
            ModuleCode = ResolveAuditModule(entityType),
            EntityType = entityType,
            EntityId = entityId.ToString("N"),
            Action = action,
            Outcome = "Succeeded",
            OccurredAtUtc = DateTimeOffset.UtcNow,
            CorrelationId = Activity.Current?.TraceId.ToString(),
            RequestId = Activity.Current?.Id
        };
        Db.AuditEvents.Add(auditEvent);
        Db.AuditOutbox.Add(new AuditOutbox { AuditEventId = auditEvent.Id });
    }

    private static string ResolveAuditModule(string entityType) => entityType switch
    {
        "MilkCollection" or "MilkCollectionCorrection" or "MilkCollectionAdjustment" => "MilkCollection",
        "FarmerSettlement" or "FarmerPayment" or "FarmerAdvance" or "FarmerLedgerEntry" => "FarmerFinance",
        "InventoryPurchase" or "InventorySale" or "InventoryStockMovement" => "Inventory",
        "BankPaymentBatch" or "BeneficiaryBankAccount" => "BankPayments",
        "Worker" or "WorkerAttendance" or "WorkerPayroll" => "Workforce",
        "Expense" or "ExpenseReport" => "Expenses",
        "MilkReceipt" or "MilkTransfer" or "MilkDispatch" => "Chilling",
        "DistributionDispatch" or "CustomerInvoice" or "CustomerPayment" => "Distribution",
        "AnimalRecord" or "AnimalTreatment" or "AnimalHealthAlert" => "Livestock",
        "TenantSubscription" or "SubscriptionAdjustment" => "Subscriptions",
        _ => "Operations"
    };

    protected async Task<List<OperationalAuditEntry>> GetHistoryAsync(Guid tenantId, string entityType, Guid entityId, CancellationToken cancellationToken)
    {
        var rows = await Db.OperationalAuditLogs.AsNoTracking()
            .Where(item => item.TenantId == tenantId && item.EntityType == entityType && item.EntityId == entityId)
            .Select(item => new OperationalAuditEntry(item.Id, item.ActionName, item.PerformedBy, item.Timestamp, item.Details))
            .ToListAsync(cancellationToken);
        return rows.OrderByDescending(item => item.Timestamp).ThenByDescending(item => item.Id).ToList();
    }

    protected static string? CleanOptional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
