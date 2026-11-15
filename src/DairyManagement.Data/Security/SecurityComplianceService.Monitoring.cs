using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Security;

public sealed partial class SecurityComplianceService
{
    public async Task<IReadOnlyList<SecurityEventView>> GetSecurityEventsAsync(int page, int pageSize, CancellationToken ct)
    {
        if (!_tenant.IsPlatformAdmin) await RequirePermissionAsync("Security.View", ct);
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = _db.SecurityEvents.AsNoTracking().AsQueryable();
        if (!_tenant.IsPlatformAdmin) query = query.Where(x => x.TenantId == RequireTenantId());
        return await query.OrderByDescending(x => x.OccurredAtUtc).ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new SecurityEventView(x.Id, x.TenantId, x.ActorUserId, x.EventCode, x.Outcome,
                x.Severity, x.OccurredAtUtc, x.CorrelationId)).ToListAsync(ct);
    }

    public async Task RecordSecurityEventAsync(RecordSecurityEventCommand command, CancellationToken ct)
    {
        var tenantId = command.TenantId;
        if (tenantId.HasValue && !await _db.Tenants.AnyAsync(x => x.Id == tenantId && x.IsActive, ct)) tenantId = null;
        var subjectHash = string.IsNullOrWhiteSpace(command.SubjectIdentifier) ? null
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(command.SubjectIdentifier.Trim().ToUpperInvariant())));
        var eventCode = SafeEventCode(command.EventCode);
        var outcome = command.Outcome is "Succeeded" or "Failed" or "LockedOut" or "Denied" ? command.Outcome : "Observed";
        var now = DateTimeOffset.UtcNow;
        var securityEvent = new SecurityEvent
        {
            TenantId = tenantId, ActorUserId = command.ActorUserId, EventCode = eventCode,
            Outcome = outcome, Severity = command.Severity, SubjectHash = subjectHash,
            CorrelationId = System.Diagnostics.Activity.Current?.TraceId.ToString(), OccurredAtUtc = now
        };
        _db.SecurityEvents.Add(securityEvent);
        await _db.SaveChangesAsync(ct);

        var ruleCode = eventCode switch
        {
            "Authentication.LoginFailed" => "AUTH_LOGIN_FAILURE",
            "Authentication.AccountLockedOut" => "AUTH_ACCOUNT_LOCKOUT",
            "Authorization.Denied" => "AUTHZ_REPEATED_DENIAL",
            "Security.RoleChanged" => "SEC_PRIVILEGED_ROLE_CHANGE",
            "Security.PermissionChanged" => "SEC_PERMISSION_CHANGE",
            "Security.ConfigurationChanged" => "SEC_CONFIGURATION_CHANGE",
            "Export.Completed" => "SEC_SENSITIVE_EXPORT",
            "Payment.Reversed" => "FIN_PAYMENT_REVERSAL",
            "Webhook.VerificationFailed" => "WEBHOOK_SIGNATURE_FAILURE",
            "Backup.JobFailed" => "BACKUP_JOB_FAILURE",
            "Backup.RestoreTestFailed" => "BACKUP_RESTORE_FAILURE",
            _ => null
        };
        if (ruleCode is null || subjectHash is null) return;
        var policy = await _db.SecurityPolicies.AsNoTracking().Where(x => x.RuleCode == ruleCode
            && (x.TenantId == tenantId || x.TenantId == null) && x.IsEnabled)
            .OrderByDescending(x => x.TenantId.HasValue).FirstOrDefaultAsync(ct);
        var defaultThreshold = ruleCode switch
        {
            "AUTH_LOGIN_FAILURE" => 5,
            "AUTHZ_REPEATED_DENIAL" => 10,
            "SEC_SENSITIVE_EXPORT" or "FIN_PAYMENT_REVERSAL" => 3,
            "WEBHOOK_SIGNATURE_FAILURE" => 5,
            _ => 1
        };
        var threshold = Math.Clamp(policy?.ThresholdCount ?? defaultThreshold, 1, 1000);
        var window = Math.Clamp(policy?.WindowMinutes ?? 15, 1, 10080);
        var dedupeMinutes = Math.Clamp(policy?.DeduplicationMinutes ?? 30, 1, 10080);
        var severity = policy?.Severity ?? (ruleCode == "AUTH_LOGIN_FAILURE" || ruleCode == "AUTHZ_REPEATED_DENIAL"
            ? SecuritySeverity.Medium : SecuritySeverity.High);
        var count = await _db.SecurityEvents.AsNoTracking().CountAsync(x => x.EventCode == eventCode
            && x.SubjectHash == subjectHash && x.TenantId == tenantId && x.OccurredAtUtc >= now.AddMinutes(-window), ct);
        if (count < threshold) return;
        var dedupeKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{eventCode}:{subjectHash}")));
        var existing = await _db.SecurityAlerts.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.RuleCode == ruleCode
            && x.DeduplicationKey == dedupeKey && (x.State == SecurityAlertState.Open || x.State == SecurityAlertState.Acknowledged)
            && x.LastSeenAtUtc >= now.AddMinutes(-dedupeMinutes), ct);
        if (existing is null)
        {
            var alert = new SecurityAlert
            {
                TenantId = tenantId, RuleCode = ruleCode, Severity = severity,
                DeduplicationKey = dedupeKey, Summary = ruleCode switch
                {
                    "AUTH_LOGIN_FAILURE" => "Repeated failed sign-in attempts were recorded.",
                    "AUTHZ_REPEATED_DENIAL" => "Repeated authorization denials were recorded.",
                    "SEC_PRIVILEGED_ROLE_CHANGE" => "A privileged role change was recorded.",
                    "SEC_PERMISSION_CHANGE" => "A permission change was approved and applied.",
                    "SEC_CONFIGURATION_CHANGE" => "A sensitive security configuration change was recorded.",
                    "SEC_SENSITIVE_EXPORT" => "Repeated sensitive data exports were recorded.",
                    "FIN_PAYMENT_REVERSAL" => "Repeated payment reversals were recorded.",
                    "WEBHOOK_SIGNATURE_FAILURE" => "Repeated payment webhook signature failures were recorded.",
                    "BACKUP_JOB_FAILURE" => "A backup job failure was recorded.",
                    "BACKUP_RESTORE_FAILURE" => "A restore test failure was recorded.",
                    _ => "An account lockout was recorded."
                },
                EventCount = count, FirstSeenAtUtc = now.AddMinutes(-window), LastSeenAtUtc = now
            };
            _db.SecurityAlerts.Add(alert);
            AddAudit(tenantId, null, "Security", "SecurityAlert", alert.Id.ToString("N"), "Created",
                JsonSerializer.Serialize(new { alert.RuleCode, alert.Severity }));
        }
        else
        {
            existing.EventCount = count;
            existing.LastSeenAtUtc = now;
        }
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<SecurityPolicyView>> GetSecurityPoliciesAsync(CancellationToken ct)
    {
        if (!_tenant.IsPlatformAdmin) await RequirePermissionAsync("Security.View", ct);
        var query = _db.SecurityPolicies.AsNoTracking().AsQueryable();
        if (_tenant.IsPlatformAdmin) query = query.Where(x => x.TenantId == null);
        else
        {
            var tenantId = RequireTenantId();
            query = query.Where(x => x.TenantId == null || x.TenantId == tenantId);
        }
        return await query.OrderBy(x => x.RuleCode).ThenBy(x => x.TenantId).Take(100)
            .Select(x => new SecurityPolicyView(x.Id, x.TenantId, x.RuleCode, x.IsEnabled, x.Severity,
                x.ThresholdCount, x.WindowMinutes, x.DeduplicationMinutes, x.UpdatedAtUtc, x.UpdatedByUserId))
            .ToListAsync(ct);
    }

    public async Task SaveSecurityPolicyAsync(SaveSecurityPolicyCommand command, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var actor = await RequireActiveOwnerAsync(tenantId, ct);
        var ruleCode = command.RuleCode.Trim().ToUpperInvariant();
        if (ruleCode is not ("AUTH_LOGIN_FAILURE" or "AUTH_ACCOUNT_LOCKOUT" or "AUTHZ_REPEATED_DENIAL"
            or "SEC_PRIVILEGED_ROLE_CHANGE" or "SEC_PERMISSION_CHANGE" or "SEC_SENSITIVE_EXPORT"
            or "FIN_PAYMENT_REVERSAL" or "WEBHOOK_SIGNATURE_FAILURE" or "BACKUP_JOB_FAILURE"
            or "BACKUP_RESTORE_FAILURE" or "SEC_CONFIGURATION_CHANGE"))
            throw new InvalidOperationException("Choose a supported security alert rule.");
        if (!Enum.IsDefined(command.Severity)) throw new InvalidOperationException("Choose a valid alert severity.");
        if (command.ThresholdCount is < 1 or > 1000 || command.WindowMinutes is < 1 or > 10080
            || command.DeduplicationMinutes is < 1 or > 10080)
            throw new InvalidOperationException("Threshold, window and deduplication values are outside the supported range.");

        await using var transaction = _db.Database.IsRelational() ? await _db.Database.BeginTransactionAsync(ct) : null;
        var policy = await _db.SecurityPolicies.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.RuleCode == ruleCode, ct);
        if (policy is null)
            _db.SecurityPolicies.Add(policy = new SecurityPolicy { TenantId = tenantId, RuleCode = ruleCode,
                UpdatedByUserId = actor.Id });
        policy.IsEnabled = command.IsEnabled;
        policy.Severity = command.Severity;
        policy.ThresholdCount = command.ThresholdCount;
        policy.WindowMinutes = command.WindowMinutes;
        policy.DeduplicationMinutes = command.DeduplicationMinutes;
        policy.UpdatedAtUtc = DateTimeOffset.UtcNow;
        policy.UpdatedByUserId = actor.Id;
        AddAudit(tenantId, actor.Id, "Security", "SecurityPolicy", ruleCode, "AlertPolicyUpdated",
            JsonSerializer.Serialize(new { policy.IsEnabled, policy.Severity, policy.ThresholdCount,
                policy.WindowMinutes, policy.DeduplicationMinutes, Reason = command.Reason.Trim() }));
        await RecordSecurityEventAsync(new RecordSecurityEventCommand(tenantId, actor.Id,
            "Security.ConfigurationChanged", "Succeeded", SecuritySeverity.Informational, ruleCode), ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<SecurityAlertView>> GetSecurityAlertsAsync(bool openOnly, CancellationToken ct)
    {
        if (!_tenant.IsPlatformAdmin) await RequirePermissionAsync("Security.View", ct);
        var query = _db.SecurityAlerts.AsNoTracking().AsQueryable();
        if (!_tenant.IsPlatformAdmin) query = query.Where(x => x.TenantId == RequireTenantId());
        if (openOnly) query = query.Where(x => x.State == SecurityAlertState.Open || x.State == SecurityAlertState.Acknowledged);
        return await query.OrderByDescending(x => x.Severity).ThenByDescending(x => x.LastSeenAtUtc).Take(500)
            .Select(x => new SecurityAlertView(x.Id, x.TenantId, x.RuleCode, x.Severity, x.State,
                x.Summary, x.EventCount, x.FirstSeenAtUtc, x.LastSeenAtUtc)).ToListAsync(ct);
    }

    public async Task ReviewSecurityAlertAsync(Guid alertId, SecurityAlertReviewCommand command, CancellationToken ct)
    {
        Guid? tenantId = _tenant.IsPlatformAdmin ? null : RequireTenantId();
        if (!_tenant.IsPlatformAdmin && !_tenant.IsOwner && !await HasPermissionAsync("Security.ReviewAlerts", "Tenant", null, ct))
            throw new UnauthorizedAccessException("Security alert review permission is required.");
        var actorId = RequireActorId();
        var alert = await _db.SecurityAlerts.SingleOrDefaultAsync(x => x.Id == alertId && x.TenantId == tenantId, ct)
            ?? throw new KeyNotFoundException("Security alert was not found in this scope.");
        if (command.State == SecurityAlertState.Open) throw new InvalidOperationException("An alert cannot be changed back to Open.");
        if (alert.State is SecurityAlertState.Resolved or SecurityAlertState.Dismissed)
            throw new InvalidOperationException("This alert is already closed.");
        alert.State = command.State;
        _db.SecurityAlertReviews.Add(new SecurityAlertReview
        {
            AlertId = alert.Id, ActorUserId = actorId, Action = command.State.ToString(), Reason = command.Reason.Trim()
        });
        AddAudit(tenantId, actorId, "Security", "SecurityAlert", alert.Id.ToString("N"), "Reviewed",
            JsonSerializer.Serialize(new { command.State }));
        await _db.SaveChangesAsync(ct);
    }

    private static string SafeEventCode(string value)
    {
        var normalized = value.Trim();
        return normalized is "Authentication.LoginFailed" or "Authentication.AccountLockedOut"
            or "Authentication.LoginSucceeded" or "Authorization.Denied" or "Security.PermissionChanged"
            or "Security.RoleChanged" or "Export.Completed" or "Payment.Reversed" or "Webhook.VerificationFailed"
            or "Security.ConfigurationChanged" or "Backup.JobFailed" or "Backup.RestoreTestFailed" or "Approval.Requested"
            ? normalized : "Security.Other";
    }
}
