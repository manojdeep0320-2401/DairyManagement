using System.Text.Json;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Security;

public sealed partial class SecurityComplianceService
{
    public async Task<BackupStatusView> GetBackupStatusAsync(Guid? tenantId, CancellationToken ct)
    {
        if (!_tenant.IsPlatformAdmin)
        {
            var currentTenant = RequireTenantId();
            if (tenantId.HasValue && tenantId != currentTenant) throw new UnauthorizedAccessException("Cross-tenant backup access is not allowed.");
            tenantId = currentTenant;
            if (!_tenant.IsOwner) await RequirePermissionAsync("Backups.View", ct);
        }
        var jobsQuery = _db.BackupJobRecords.AsNoTracking().Where(x => x.TenantId == tenantId);
        var recent = await jobsQuery.OrderByDescending(x => x.ReceivedAtUtc).Take(20)
            .Select(x => new BackupJobRecordView(x.Id, x.ProviderCode, x.ExternalJobId, x.Outcome,
                x.StartedAtUtc, x.CompletedAtUtc, x.SizeBytes, x.ErrorCode, x.ReceivedAtUtc)).ToListAsync(ct);
        var successfulAt = await jobsQuery.Where(x => x.Outcome == BackupOutcome.Succeeded)
            .MaxAsync(x => (DateTimeOffset?)x.CompletedAtUtc, ct);
        var latestAt = await jobsQuery.MaxAsync(x => (DateTimeOffset?)x.ReceivedAtUtc, ct);
        var failures = await jobsQuery.CountAsync(x => x.Outcome == BackupOutcome.Failed
            && x.ReceivedAtUtc >= DateTimeOffset.UtcNow.AddDays(-30), ct);
        var latestOutcome = recent.FirstOrDefault()?.Outcome;
        return new BackupStatusView(recent.FirstOrDefault()?.ProviderCode ?? "NotConfigured", tenantId,
            successfulAt, latestAt, latestOutcome, failures, recent);
    }

    public async Task RecordBackupJobAsync(CreateBackupRecordCommand command, CancellationToken ct)
    {
        if (!_tenant.IsPlatformAdmin) throw new UnauthorizedAccessException("Only an authenticated platform administrator can record provider backup status.");
        if (command.SizeBytes < 0) throw new InvalidOperationException("Backup size cannot be negative.");
        if (command.CompletedAtUtc.HasValue && command.CompletedAtUtc.Value < command.StartedAtUtc)
            throw new InvalidOperationException("Backup completion cannot precede its start.");
        if (command.Outcome == BackupOutcome.Succeeded && !command.CompletedAtUtc.HasValue)
            throw new InvalidOperationException("A successful backup needs a completion timestamp reported by the provider.");
        var provider = command.ProviderCode.Trim();
        var externalId = command.ExternalJobId.Trim();
        var duplicate = await _db.BackupJobRecords.SingleOrDefaultAsync(x => x.ProviderCode == provider
            && x.ExternalJobId == externalId, ct);
        if (duplicate is not null)
        {
            if (duplicate.TenantId == command.TenantId && duplicate.Outcome == command.Outcome
                && duplicate.StartedAtUtc == command.StartedAtUtc && duplicate.CompletedAtUtc == command.CompletedAtUtc)
                return;
            throw new InvalidOperationException("The provider job ID already exists with different status details.");
        }
        var job = new BackupJobRecord
        {
            TenantId = command.TenantId, ProviderCode = provider, ExternalJobId = externalId,
            Outcome = command.Outcome, StartedAtUtc = command.StartedAtUtc,
            CompletedAtUtc = command.CompletedAtUtc, SizeBytes = command.SizeBytes,
            ErrorCode = command.ErrorCode?.Trim()
        };
        _db.BackupJobRecords.Add(job);
        AddAudit(command.TenantId, RequireActorId(), "Backups", "BackupJob", job.Id.ToString("N"), "ProviderStatusRecorded",
            JsonSerializer.Serialize(new { job.ProviderCode, job.Outcome }));
        if (job.Outcome == BackupOutcome.Failed)
            AddSecurityEvent(command.TenantId, RequireActorId(), "Backup.JobFailed", "Failed", SecuritySeverity.High);
        await _db.SaveChangesAsync(ct);
    }

    public async Task RecordBackupVerificationAsync(CreateBackupVerificationCommand command, CancellationToken ct)
    {
        if (!_tenant.IsPlatformAdmin) throw new UnauthorizedAccessException("Only a platform administrator can record provider backup verification evidence.");
        var job = await _db.BackupJobRecords.SingleOrDefaultAsync(x => x.Id == command.BackupJobRecordId, ct)
            ?? throw new KeyNotFoundException("Backup job was not found.");
        if (command.Succeeded && job.Outcome != BackupOutcome.Succeeded)
            throw new InvalidOperationException("Only a successful backup can have a successful verification.");
        if (!string.IsNullOrWhiteSpace(command.ContentHash) && command.ContentHash.Length is not (64 or 128))
            throw new InvalidOperationException("Verification content hash length is invalid.");
        var verifiedBy = RequireActorId();
        var verification = new BackupVerification
        {
            BackupJobRecordId = job.Id, VerificationType = command.VerificationType.Trim(),
            Succeeded = command.Succeeded, ContentHash = command.ContentHash?.Trim().ToUpperInvariant(),
            VerifiedBy = verifiedBy, EvidenceReference = command.EvidenceReference?.Trim()
        };
        _db.BackupVerifications.Add(verification);
        AddAudit(job.TenantId, verifiedBy, "Backups", "BackupVerification", verification.Id.ToString("N"), "Recorded",
            JsonSerializer.Serialize(new { job.Id, verification.VerificationType, verification.Succeeded }));
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<BackupVerificationView>> GetBackupVerificationsAsync(Guid backupJobRecordId, CancellationToken ct)
    {
        if (!_tenant.IsPlatformAdmin && !_tenant.IsOwner) await RequirePermissionAsync("Backups.View", ct);
        var job = await _db.BackupJobRecords.AsNoTracking().SingleOrDefaultAsync(x => x.Id == backupJobRecordId
            && (_tenant.IsPlatformAdmin || x.TenantId == RequireTenantId()), ct);
        if (job is null) throw new KeyNotFoundException("Backup job was not found in this scope.");
        return await _db.BackupVerifications.AsNoTracking().Where(x => x.BackupJobRecordId == backupJobRecordId)
            .OrderByDescending(x => x.VerifiedAtUtc).Take(100)
            .Select(x => new BackupVerificationView(x.Id, x.BackupJobRecordId, x.VerificationType, x.Succeeded,
                x.ContentHash, x.VerifiedBy, x.VerifiedAtUtc, x.EvidenceReference)).ToListAsync(ct);
    }

    public async Task RecordRestoreTestAsync(CreateRestoreTestCommand command, CancellationToken ct)
    {
        Guid? tenantId;
        string actorId;
        if (_tenant.IsPlatformAdmin) { tenantId = command.TenantId; actorId = RequireActorId(); }
        else
        {
            tenantId = RequireTenantId();
            var actor = await RequireActiveOwnerAsync(tenantId.Value, ct);
            actorId = actor.Id;
            if (command.TenantId.HasValue && command.TenantId != tenantId)
                throw new UnauthorizedAccessException("Cross-tenant restore test access is not allowed.");
        }
        if (command.CompletedAtUtc.HasValue && command.CompletedAtUtc.Value < command.StartedAtUtc)
            throw new InvalidOperationException("Restore test completion cannot precede its start.");
        if (command.Outcome == RestoreTestOutcome.Succeeded && !command.CompletedAtUtc.HasValue)
            throw new InvalidOperationException("A successful restore test requires a completion timestamp.");
        if (command.BackupJobRecordId.HasValue && !await _db.BackupJobRecords.AnyAsync(x => x.Id == command.BackupJobRecordId
            && x.TenantId == tenantId && x.Outcome == BackupOutcome.Succeeded, ct))
            throw new InvalidOperationException("Choose a successful backup record from the same tenant.");
        var test = new RestoreTestRecord
        {
            TenantId = tenantId, BackupJobRecordId = command.BackupJobRecordId, Outcome = command.Outcome,
            StartedAtUtc = command.StartedAtUtc, CompletedAtUtc = command.CompletedAtUtc,
            EvidenceReference = command.EvidenceReference?.Trim(), Reason = command.Reason.Trim(), RecordedByUserId = actorId
        };
        _db.RestoreTestRecords.Add(test);
        AddAudit(tenantId, actorId, "Backups", "RestoreTest", test.Id.ToString("N"), "Recorded",
            JsonSerializer.Serialize(new { test.Outcome, test.BackupJobRecordId }));
        if (test.Outcome == RestoreTestOutcome.Failed)
            AddSecurityEvent(tenantId, actorId, "Backup.RestoreTestFailed", "Failed", SecuritySeverity.High);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<RestoreTestView>> GetRestoreTestsAsync(Guid? tenantId, CancellationToken ct)
    {
        if (!_tenant.IsPlatformAdmin)
        {
            var currentTenant = RequireTenantId();
            if (tenantId.HasValue && tenantId != currentTenant) throw new UnauthorizedAccessException("Cross-tenant restore history access is not allowed.");
            tenantId = currentTenant;
            if (!_tenant.IsOwner) await RequirePermissionAsync("Backups.View", ct);
        }
        return await _db.RestoreTestRecords.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderByDescending(x => x.StartedAtUtc).Take(500)
            .Select(x => new RestoreTestView(x.Id, x.TenantId, x.BackupJobRecordId, x.Outcome,
                x.StartedAtUtc, x.CompletedAtUtc, x.EvidenceReference, x.Reason, x.RecordedByUserId)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<RetentionPolicyView>> GetRetentionPoliciesAsync(CancellationToken ct)
    {
        Guid? tenantId = _tenant.IsPlatformAdmin ? null : RequireTenantId();
        if (!_tenant.IsPlatformAdmin && !_tenant.IsOwner) await RequirePermissionAsync("Retention.View", ct);
        var query = _db.DataRetentionPolicies.AsNoTracking().AsQueryable();
        if (!_tenant.IsPlatformAdmin) query = query.Where(x => x.TenantId == tenantId || x.TenantId == null);
        return await query.OrderBy(x => x.RecordCategory).Take(500)
            .Select(x => new RetentionPolicyView(x.Id, x.TenantId, x.RecordCategory, x.RetainForDays, x.ArchiveForDays,
                x.ArchiveDestinationCode, x.RequiresSecondApprovalToReduce, x.IsEnabled, x.UpdatedAtUtc, x.UpdatedByUserId)).ToListAsync(ct);
    }

    public async Task SaveRetentionPolicyAsync(SaveRetentionPolicyCommand command, CancellationToken ct)
    {
        Guid? tenantId;
        string actorId;
        if (_tenant.IsPlatformAdmin) { tenantId = command.TenantId; actorId = RequireActorId(); }
        else
        {
            tenantId = RequireTenantId();
            actorId = (await RequireActiveOwnerAsync(tenantId.Value, ct)).Id;
            if (command.TenantId.HasValue && command.TenantId != tenantId)
                throw new UnauthorizedAccessException("Cross-tenant retention management is not allowed.");
        }
        if (command.ArchiveForDays > 0 && command.ArchiveForDays < command.RetainForDays)
            throw new InvalidOperationException("Archive retention cannot be shorter than active retention.");
        var category = command.RecordCategory.Trim();
        var existing = await _db.DataRetentionPolicies.SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.RecordCategory == category, ct);
        if (existing is not null && command.RetainForDays < existing.RetainForDays)
            throw new InvalidOperationException("Retention reductions require a separate approved policy workflow and qualified legal review; this release does not lower configured retention.");
        if (existing is null)
            _db.DataRetentionPolicies.Add(new DataRetentionPolicy
            {
                TenantId = tenantId, RecordCategory = category, RetainForDays = command.RetainForDays,
                ArchiveForDays = command.ArchiveForDays, ArchiveDestinationCode = command.ArchiveDestinationCode.Trim(),
                IsEnabled = command.IsEnabled, UpdatedByUserId = actorId
            });
        else
        {
            existing.RetainForDays = command.RetainForDays;
            existing.ArchiveForDays = command.ArchiveForDays;
            existing.ArchiveDestinationCode = command.ArchiveDestinationCode.Trim();
            existing.IsEnabled = command.IsEnabled;
            existing.UpdatedByUserId = actorId;
            existing.UpdatedAtUtc = DateTimeOffset.UtcNow;
        }
        AddAudit(tenantId, actorId, "Retention", "DataRetentionPolicy", category, "PolicyUpdated",
            JsonSerializer.Serialize(new { command.RetainForDays, command.ArchiveForDays, command.IsEnabled }));
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<LegalHoldView>> GetLegalHoldsAsync(CancellationToken ct)
    {
        Guid? tenantId = _tenant.IsPlatformAdmin ? null : RequireTenantId();
        if (!_tenant.IsPlatformAdmin && !_tenant.IsOwner) await RequirePermissionAsync("Retention.View", ct);
        var query = _db.LegalHoldRecords.AsNoTracking().AsQueryable();
        if (!_tenant.IsPlatformAdmin) query = query.Where(x => x.TenantId == tenantId);
        return await query.OrderByDescending(x => x.PlacedAtUtc).Take(500)
            .Select(x => new LegalHoldView(x.Id, x.TenantId, x.RecordCategory, x.EntityType, x.EntityId,
                x.HoldReference, x.Reason, x.PlacedByUserId, x.PlacedAtUtc, x.ReleasedByUserId,
                x.ReleasedAtUtc, x.ReleaseReason)).ToListAsync(ct);
    }

    public async Task PlaceLegalHoldAsync(PlaceLegalHoldCommand command, CancellationToken ct)
    {
        Guid? tenantId;
        string actorId;
        if (_tenant.IsPlatformAdmin) { tenantId = command.TenantId; actorId = RequireActorId(); }
        else
        {
            tenantId = RequireTenantId();
            actorId = (await RequireActiveOwnerAsync(tenantId.Value, ct)).Id;
            if (command.TenantId.HasValue && command.TenantId != tenantId)
                throw new UnauthorizedAccessException("Cross-tenant legal holds are not allowed.");
        }
        var hold = new LegalHoldRecord
        {
            TenantId = tenantId, RecordCategory = command.RecordCategory.Trim(),
            EntityType = command.EntityType?.Trim(), EntityId = command.EntityId?.Trim(),
            HoldReference = command.HoldReference.Trim(), Reason = command.Reason.Trim(), PlacedByUserId = actorId
        };
        _db.LegalHoldRecords.Add(hold);
        AddAudit(tenantId, actorId, "Retention", "LegalHold", hold.Id.ToString("N"), "Placed");
        await _db.SaveChangesAsync(ct);
    }

    public async Task ReleaseLegalHoldAsync(ReleaseLegalHoldCommand command, CancellationToken ct)
    {
        Guid? tenantId = _tenant.IsPlatformAdmin ? null : RequireTenantId();
        var actorId = RequireActorId();
        if (!_tenant.IsPlatformAdmin) await RequireActiveOwnerAsync(tenantId!.Value, ct);
        var hold = await _db.LegalHoldRecords.SingleOrDefaultAsync(x => x.Id == command.HoldId
            && x.TenantId == tenantId, ct) ?? throw new KeyNotFoundException("Legal hold was not found.");
        if (hold.ReleasedAtUtc.HasValue) throw new InvalidOperationException("This legal hold has already been released.");
        if (hold.PlacedByUserId == actorId) throw new UnauthorizedAccessException("A different Owner must release a legal hold.");
        hold.ReleasedByUserId = actorId;
        hold.ReleasedAtUtc = DateTimeOffset.UtcNow;
        hold.ReleaseReason = command.Reason.Trim();
        AddAudit(tenantId, actorId, "Retention", "LegalHold", hold.Id.ToString("N"), "Released");
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<RetentionExecutionView>> GetRetentionExecutionsAsync(CancellationToken ct)
    {
        var query = _db.RetentionExecutionHistories.AsNoTracking().AsQueryable();
        if (!_tenant.IsPlatformAdmin)
        {
            await RequirePermissionAsync("Retention.View", ct);
            var tenantId = RequireTenantId().ToString();
            query = query.Where(x => x.TenantId == tenantId);
        }
        return await query.OrderByDescending(x => x.StartedAtUtc).Take(500)
            .Select(x => new RetentionExecutionView(x.Id, x.RecordCategory, x.TenantId, x.StartedAtUtc,
                x.CompletedAtUtc, x.ArchivedCount, x.DeletedCount, x.HeldCount, x.Outcome, x.ErrorCode)).ToListAsync(ct);
    }
}
