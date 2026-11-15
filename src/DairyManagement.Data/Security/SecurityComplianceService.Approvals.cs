using System.Text.Json;
using System.Security.Cryptography;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Security;

public sealed partial class SecurityComplianceService
{
    public async Task<ApprovalPolicyView> SaveApprovalPolicyAsync(SaveApprovalPolicyCommand command, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var actor = await RequireActiveOwnerAsync(tenantId, ct);
        if (command.Steps is null || command.Steps.Count is < 1 or > 5)
            throw new InvalidOperationException("An approval policy needs between one and five approval steps.");
        if (command.AmountThreshold is < 0) throw new InvalidOperationException("Amount threshold cannot be negative.");
        await EnsureCatalogAsync(ct);
        var steps = command.Steps.Select(x => new ApprovalStepDefinition(x.RequiredRoleName.Trim(),
            string.IsNullOrWhiteSpace(x.RequiredPermissionCode) ? null : x.RequiredPermissionCode.Trim(), x.RequiredApprovals)).ToList();
        foreach (var step in steps)
        {
            if (step.RequiredRoleName is DairyRoles.SuperAdmin or DairyRoles.FarmerPortal || !await _roles.RoleExistsAsync(step.RequiredRoleName))
                throw new InvalidOperationException("Approval steps must use an active tenant role.");
            if (step.RequiredPermissionCode is not null && !await _db.PermissionDefinitions.AnyAsync(x => x.Code == step.RequiredPermissionCode
                && x.IsEnabled && !x.IsPlatformPermission, ct)) throw new InvalidOperationException("An approval step uses an unknown tenant permission.");
        }

        var code = command.Code.Trim().ToUpperInvariant();
        var policy = await _db.ApprovalPolicies.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Code == code, ct);
        var now = DateTimeOffset.UtcNow;
        if (policy is null)
        {
            policy = new ApprovalPolicy
            {
                TenantId = tenantId, Code = code, ModuleCode = command.ModuleCode.Trim(),
                ActionCode = command.ActionCode.Trim(), IsEnabled = command.IsEnabled,
                CurrentVersion = 1, UpdatedByUserId = actor.Id, RowVersion = NewVersion()
            };
            _db.ApprovalPolicies.Add(policy);
        }
        else
        {
            if (policy.ModuleCode != command.ModuleCode.Trim() || policy.ActionCode != command.ActionCode.Trim())
                throw new InvalidOperationException("A policy code cannot be reassigned to another action.");
            policy.IsEnabled = command.IsEnabled;
            policy.CurrentVersion++;
            policy.UpdatedAtUtc = now;
            policy.UpdatedByUserId = actor.Id;
            policy.RowVersion = NewVersion();
            var prior = await _db.ApprovalPolicyVersions.SingleOrDefaultAsync(x => x.TenantId == tenantId
                && x.PolicyId == policy.Id && x.Version == policy.CurrentVersion - 1 && x.EffectiveToUtc == null, ct);
            if (prior is not null) prior.EffectiveToUtc = now;
        }
        var version = new ApprovalPolicyVersion
        {
            TenantId = tenantId, PolicyId = policy.Id, Version = policy.CurrentVersion,
            AmountThreshold = command.AmountThreshold, StepsJson = JsonSerializer.Serialize(steps),
            EffectiveFromUtc = now, CreatedByUserId = actor.Id
        };
        _db.ApprovalPolicyVersions.Add(version);
        AddAudit(tenantId, actor.Id, "Security", "ApprovalPolicy", policy.Id.ToString("N"), "VersionCreated",
            JsonSerializer.Serialize(new { policy.Code, version.Version, policy.ModuleCode, policy.ActionCode }));
        await _db.SaveChangesAsync(ct);
        return new ApprovalPolicyView(policy.Id, policy.Code, policy.ModuleCode, policy.ActionCode,
            policy.IsEnabled, policy.CurrentVersion, version.AmountThreshold, steps);
    }

    public async Task<IReadOnlyList<ApprovalPolicyView>> GetApprovalPoliciesAsync(CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        await RequirePermissionAsync("Security.View", ct);
        var policies = await _db.ApprovalPolicies.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.ModuleCode).ThenBy(x => x.Code).ToListAsync(ct);
        var results = new List<ApprovalPolicyView>(policies.Count);
        foreach (var policy in policies)
        {
            var version = await _db.ApprovalPolicyVersions.AsNoTracking().Where(x => x.TenantId == tenantId
                && x.PolicyId == policy.Id && x.Version == policy.CurrentVersion)
                .Select(x => new { x.AmountThreshold, x.StepsJson }).SingleOrDefaultAsync(ct);
            results.Add(new ApprovalPolicyView(policy.Id, policy.Code, policy.ModuleCode, policy.ActionCode,
                policy.IsEnabled, policy.CurrentVersion, version?.AmountThreshold,
                version is null ? [] : JsonSerializer.Deserialize<IReadOnlyList<ApprovalStepDefinition>>(version.StepsJson) ?? []));
        }
        return results;
    }

    public async Task<Guid> RequestApprovalAsync(RequestApprovalCommand command, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var actorId = RequireActorId();
        if (string.IsNullOrWhiteSpace(command.IdempotencyKey)) throw new InvalidOperationException("An idempotency key is required.");
        var key = command.IdempotencyKey.Trim();
        var existing = await _db.ApprovalRequests.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == key, ct);
        if (existing is not null) return existing.Id;
        if (!await _users.Users.AnyAsync(x => x.Id == actorId && x.TenantId == tenantId && x.IsActive, ct))
            throw new UnauthorizedAccessException("An active tenant user is required.");
        var policy = await _db.ApprovalPolicies.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.Id == command.PolicyId && x.IsEnabled, ct) ?? throw new InvalidOperationException("The approval policy is not active.");
        await ValidateApprovalSourceAsync(tenantId, command.SourceEntityType, command.SourceEntityId,
            command.ExpectedRowVersion, ct);
        var version = await _db.ApprovalPolicyVersions.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.PolicyId == policy.Id && x.Version == policy.CurrentVersion, ct)
            ?? throw new InvalidOperationException("The approval policy has no active version.");
        if (version.AmountThreshold.HasValue && (!command.Amount.HasValue || command.Amount.Value < version.AmountThreshold.Value))
            throw new InvalidOperationException("This approval policy applies only at or above its configured amount threshold.");
        var steps = JsonSerializer.Deserialize<List<ApprovalStepDefinition>>(version.StepsJson)
            ?? throw new InvalidOperationException("The approval policy step snapshot is invalid.");
        if (steps.Count == 0) throw new InvalidOperationException("The approval policy has no approval steps.");
        using var sourceDoc = JsonDocument.Parse(command.SourceSnapshotJson);
        var safeSnapshot = SanitizeSnapshot(sourceDoc.RootElement, command.SourceEntityType, command.SourceEntityId,
            command.ExpectedRowVersion, command.Amount);
        var now = DateTimeOffset.UtcNow;
        var request = new ApprovalRequest
        {
            TenantId = tenantId, PolicyVersionId = version.Id, ModuleCode = policy.ModuleCode,
            ActionCode = policy.ActionCode, SourceEntityType = command.SourceEntityType.Trim(),
            SourceEntityId = command.SourceEntityId.Trim(), ExpectedRowVersion = command.ExpectedRowVersion?.Trim(),
            SourceSnapshotJson = safeSnapshot, Amount = command.Amount, RequestedByUserId = actorId,
            IdempotencyKey = key, Reason = command.Reason.Trim(), RequestedAtUtc = now,
            ExpiresAtUtc = now.AddDays(7), RowVersion = NewVersion()
        };
        _db.ApprovalRequests.Add(request);
        for (var i = 0; i < steps.Count; i++)
            _db.ApprovalSteps.Add(new ApprovalStep
            {
                TenantId = tenantId, ApprovalRequestId = request.Id, StepNumber = i + 1,
                RequiredRoleName = steps[i].RequiredRoleName, RequiredPermissionCode = steps[i].RequiredPermissionCode,
                RequiredApprovals = steps[i].RequiredApprovals
            });
        _db.ApprovalHistories.Add(new ApprovalHistory
        { TenantId = tenantId, ApprovalRequestId = request.Id, Action = "Requested", ActorUserId = actorId, Reason = request.Reason });
        AddAudit(tenantId, actorId, request.ModuleCode, request.SourceEntityType, request.SourceEntityId, "ApprovalRequested",
            JsonSerializer.Serialize(new { request.ActionCode, request.Amount }));
        AddSecurityEvent(tenantId, actorId, "Approval.Requested", "Succeeded", SecuritySeverity.Low);
        await _db.SaveChangesAsync(ct);
        return request.Id;
    }

    public async Task<IReadOnlyList<ApprovalRequestView>> GetApprovalRequestsAsync(bool pendingOnly, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        await RequirePermissionAsync("Security.View", ct);
        var query = _db.ApprovalRequests.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (pendingOnly) query = query.Where(x => x.State == ApprovalRequestState.Pending);
        var requests = await query.OrderByDescending(x => x.RequestedAtUtc).Take(500).ToListAsync(ct);
        var result = new List<ApprovalRequestView>(requests.Count);
        foreach (var request in requests)
        {
            var steps = await _db.ApprovalSteps.AsNoTracking().Where(x => x.TenantId == tenantId && x.ApprovalRequestId == request.Id)
                .OrderBy(x => x.StepNumber).Select(x => new { x.StepNumber, x.IsComplete }).ToListAsync(ct);
            result.Add(new ApprovalRequestView(request.Id, request.ModuleCode, request.ActionCode, request.SourceEntityType,
                request.SourceEntityId, request.State, request.RequestedByUserId, request.Reason ?? "", request.RequestedAtUtc,
                request.ExpiresAtUtc, steps.FirstOrDefault(x => !x.IsComplete)?.StepNumber ?? steps.Count, steps.Count,
                request.Amount, request.SourceSnapshotJson));
        }
        return result;
    }

    public async Task DecideApprovalAsync(Guid requestId, DecideApprovalCommand command, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var actorId = RequireActorId();
        var request = await _db.ApprovalRequests.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == requestId, ct)
            ?? throw new KeyNotFoundException("Approval request was not found.");
        if (request.State != ApprovalRequestState.Pending) throw new InvalidOperationException("This approval request is no longer pending.");
        if (request.ExpiresAtUtc <= DateTimeOffset.UtcNow)
        {
            request.State = ApprovalRequestState.Expired;
            request.CompletedAtUtc = DateTimeOffset.UtcNow;
            request.RowVersion = NewVersion();
            _db.ApprovalHistories.Add(new ApprovalHistory
            { TenantId = tenantId, ApprovalRequestId = request.Id, Action = "Expired", ActorUserId = actorId, Reason = "Approval request expired." });
            await _db.SaveChangesAsync(ct);
            throw new InvalidOperationException("This approval request has expired.");
        }
        if (request.RequestedByUserId == actorId) throw new UnauthorizedAccessException("The requester cannot approve their own request.");
        try
        {
            await ValidateApprovalSourceAsync(tenantId, request.SourceEntityType, request.SourceEntityId,
                request.ExpectedRowVersion, ct);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("stale", StringComparison.OrdinalIgnoreCase))
        {
            request.State = ApprovalRequestState.Stale;
            request.CompletedAtUtc = DateTimeOffset.UtcNow;
            request.RowVersion = NewVersion();
            _db.ApprovalHistories.Add(new ApprovalHistory
            { TenantId = tenantId, ApprovalRequestId = request.Id, Action = "Stale", ActorUserId = actorId, Reason = ex.Message });
            await _db.SaveChangesAsync(ct);
            throw;
        }
        var actorRoles = await GetTenantUserRolesAsync(actorId, tenantId, ct);
        var currentStep = await _db.ApprovalSteps.Where(x => x.TenantId == tenantId && x.ApprovalRequestId == request.Id && !x.IsComplete)
            .OrderBy(x => x.StepNumber).FirstOrDefaultAsync(ct) ?? throw new InvalidOperationException("No approval step is pending.");
        if (!actorRoles.Contains(currentStep.RequiredRoleName, StringComparer.Ordinal))
            throw new UnauthorizedAccessException("Your role does not satisfy the current approval step.");
        if (currentStep.RequiredPermissionCode is not null
            && !await HasPermissionAsync(currentStep.RequiredPermissionCode, "Tenant", null, ct))
            throw new UnauthorizedAccessException("The permission required by this approval step is missing.");
        if (await _db.ApprovalDecisions.AnyAsync(x => x.TenantId == tenantId && x.ApprovalStepId == currentStep.Id
            && x.ActorUserId == actorId, ct)) throw new InvalidOperationException("You already decided this approval step.");

        _db.ApprovalDecisions.Add(new ApprovalDecision
        {
            TenantId = tenantId, ApprovalRequestId = request.Id, ApprovalStepId = currentStep.Id,
            Decision = command.Approve ? ApprovalDecisionType.Approve : ApprovalDecisionType.Reject,
            ActorUserId = actorId, Reason = command.Reason.Trim()
        });
        var now = DateTimeOffset.UtcNow;
        if (!command.Approve)
        {
            request.State = ApprovalRequestState.Rejected;
            request.CompletedAtUtc = now;
        }
        else
        {
            currentStep.ApprovalCount++;
            if (currentStep.ApprovalCount >= currentStep.RequiredApprovals)
            {
                currentStep.IsComplete = true;
                var next = await _db.ApprovalSteps.Where(x => x.TenantId == tenantId && x.ApprovalRequestId == request.Id
                    && x.StepNumber > currentStep.StepNumber).OrderBy(x => x.StepNumber).FirstOrDefaultAsync(ct);
                if (next is null)
                {
                    request.State = ApprovalRequestState.Approved;
                    request.CompletedAtUtc = now;
                }
            }
        }
        request.RowVersion = NewVersion();
        _db.ApprovalHistories.Add(new ApprovalHistory
        {
            TenantId = tenantId, ApprovalRequestId = request.Id,
            Action = command.Approve ? "StepApproved" : "Rejected", ActorUserId = actorId, Reason = command.Reason.Trim()
        });
        AddAudit(tenantId, actorId, request.ModuleCode, request.SourceEntityType, request.SourceEntityId,
            command.Approve ? "ApprovalStepApproved" : "ApprovalRejected", JsonSerializer.Serialize(new { request.ActionCode, request.State }));
        await _db.SaveChangesAsync(ct);
    }

    public async Task CancelApprovalAsync(Guid requestId, CancelApprovalCommand command, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var actorId = RequireActorId();
        var request = await _db.ApprovalRequests.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == requestId, ct)
            ?? throw new KeyNotFoundException("Approval request was not found.");
        if (request.RequestedByUserId != actorId)
            throw new UnauthorizedAccessException("Only the requester can cancel this approval request.");
        if (request.State == ApprovalRequestState.Cancelled) return;
        if (request.State != ApprovalRequestState.Pending)
            throw new InvalidOperationException("Only a pending approval request can be cancelled.");
        if (string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Trim().Length < 3)
            throw new InvalidOperationException("Enter a cancellation reason of at least three characters.");

        request.State = ApprovalRequestState.Cancelled;
        request.CompletedAtUtc = DateTimeOffset.UtcNow;
        request.RowVersion = NewVersion();
        _db.ApprovalHistories.Add(new ApprovalHistory
        {
            TenantId = tenantId, ApprovalRequestId = request.Id, Action = "Cancelled",
            ActorUserId = actorId, Reason = command.Reason.Trim()
        });
        AddAudit(tenantId, actorId, request.ModuleCode, request.SourceEntityType, request.SourceEntityId,
            "ApprovalCancelled", JsonSerializer.Serialize(new { request.ActionCode, Reason = command.Reason.Trim() }));
        await _db.SaveChangesAsync(ct);
    }

    private static string SanitizeSnapshot(JsonElement source, string entityType, string entityId, string? rowVersion, decimal? amount)
    {
        var safe = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            ["entityType"] = entityType.Trim(), ["entityId"] = entityId.Trim(), ["expectedRowVersion"] = rowVersion,
            ["amount"] = amount
        };
        if (source.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in source.EnumerateObject())
            {
                if (property.Name is not ("status" or "code" or "date" or "count" or "tenantId" or "centreId" or "routeId")) continue;
                if (property.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null)
                    safe[property.Name] = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString()
                        : property.Value.ValueKind == JsonValueKind.Number ? property.Value.GetRawText()
                        : property.Value.ValueKind == JsonValueKind.True ? true
                        : property.Value.ValueKind == JsonValueKind.False ? false : null;
            }
        }
        return JsonSerializer.Serialize(safe);
    }

    private async Task ValidateApprovalSourceAsync(Guid tenantId, string entityTypeName, string entityId,
        string? expectedRowVersion, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(expectedRowVersion))
            throw new InvalidOperationException("Approval requires an expected source row version for concurrency safety.");
        var entityType = _db.Model.GetEntityTypes().SingleOrDefault(x => x.ClrType.Name == entityTypeName
            || x.GetTableName() == entityTypeName);
        if (entityType is null) throw new InvalidOperationException("The approval source type is not part of this application model.");
        var primaryKey = entityType.FindPrimaryKey();
        if (primaryKey is null || primaryKey.Properties.Count != 1) throw new InvalidOperationException("Approval sources need a single key.");
        var keyProperty = primaryKey.Properties[0];
        object keyValue = keyProperty.ClrType == typeof(Guid)
            ? Guid.TryParse(entityId, out var guid) ? guid : throw new InvalidOperationException("The approval source ID is invalid.")
            : keyProperty.ClrType == typeof(string) ? entityId
            : throw new InvalidOperationException("This approval source key type is not supported.");
        var source = await _db.FindAsync(entityType.ClrType, [keyValue], ct);
        if (source is null) throw new InvalidOperationException("The approval source is missing or stale.");
        var tenantProperty = source.GetType().GetProperty(nameof(ITenantOwnedEntity.TenantId));
        if (tenantProperty?.GetValue(source) is Guid sourceTenant && sourceTenant != tenantId)
            throw new UnauthorizedAccessException("Approval sources cannot cross tenant boundaries.");
        if (tenantProperty?.GetValue(source) is null && tenantProperty is not null)
            throw new UnauthorizedAccessException("Approval source is not tenant-scoped.");
        var rowVersion = source.GetType().GetProperty("RowVersion")?.GetValue(source) as byte[];
        if (rowVersion is null) throw new InvalidOperationException("Approval source does not expose a concurrency row version.");
        byte[] expected;
        try { expected = expectedRowVersion.Length == rowVersion.Length * 2
                ? Convert.FromHexString(expectedRowVersion) : Convert.FromBase64String(expectedRowVersion); }
        catch (FormatException) { throw new InvalidOperationException("Expected source row version must be base64 or hex."); }
        if (!CryptographicOperations.FixedTimeEquals(rowVersion, expected))
            throw new InvalidOperationException("Approval source is stale because its row version changed.");
    }
}
