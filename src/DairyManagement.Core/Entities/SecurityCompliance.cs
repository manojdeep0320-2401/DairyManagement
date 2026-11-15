namespace DairyManagement.Core.Entities;

public enum PermissionEffect { Allow = 1, Deny = 2 }
public enum PermissionChangeState { Pending = 1, Approved = 2, Rejected = 3, Cancelled = 4, Expired = 5 }
public enum ApprovalRequestState { Pending = 1, Approved = 2, Rejected = 3, Cancelled = 4, Expired = 5, Posted = 6, Stale = 7 }
public enum ApprovalDecisionType { Approve = 1, Reject = 2 }
public enum SecuritySeverity { Informational = 1, Low = 2, Medium = 3, High = 4, Critical = 5 }
public enum SecurityAlertState { Open = 1, Acknowledged = 2, Resolved = 3, Dismissed = 4 }
public enum ComplianceState { NotStarted = 1, InProgress = 2, ReadyForReview = 3, Accepted = 4, Finding = 5, Closed = 6 }
public enum EvidenceReviewState { Pending = 1, Accepted = 2, Rejected = 3, Expired = 4 }
public enum BackupOutcome { Running = 1, Succeeded = 2, Failed = 3, Unknown = 4 }
public enum RestoreTestOutcome { Planned = 1, Running = 2, Succeeded = 3, Failed = 4, Cancelled = 5 }
public enum PlatformSupportAccessState { PendingApproval = 1, Approved = 2, Rejected = 3, Revoked = 4, Expired = 5 }

public sealed class PermissionDefinition
{
    public required string Code { get; set; }
    public required string ModuleCode { get; set; }
    public required string DisplayName { get; set; }
    public string? Description { get; set; }
    public bool IsSensitive { get; set; }
    public bool IsPlatformPermission { get; set; }
    public bool IsEnabled { get; set; } = true;
}

public sealed class TenantRole : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string Code { get; set; }
    public required string DisplayName { get; set; }
    public required string IdentityRoleName { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public required string CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class TenantRolePermission : ITenantOwnedEntity
{
    public Guid TenantId { get; set; }
    public required string RoleName { get; set; }
    public required string PermissionCode { get; set; }
    public bool IsGranted { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string UpdatedByUserId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class TenantUserPermissionOverride : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string UserId { get; set; }
    public required string PermissionCode { get; set; }
    public PermissionEffect Effect { get; set; }
    public string ScopeType { get; set; } = "Tenant";
    public Guid? ScopeId { get; set; }
    public DateTimeOffset EffectiveFromUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? EffectiveToUtc { get; set; }
    public required string ApprovedByUserId { get; set; }
    public DateTimeOffset ApprovedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid? ChangeRequestId { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class PermissionChangeRequest : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public string ChangeType { get; set; } = "RolePermission";
    public string? RoleName { get; set; }
    public string? TargetUserId { get; set; }
    public required string PermissionCode { get; set; }
    public PermissionEffect Effect { get; set; }
    public string ScopeType { get; set; } = "Tenant";
    public Guid? ScopeId { get; set; }
    public PermissionChangeState State { get; set; } = PermissionChangeState.Pending;
    public required string Reason { get; set; }
    public required string RequestedByUserId { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReviewedByUserId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class PermissionChangeHistory : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid RequestId { get; set; }
    public required string Action { get; set; }
    public required string ActorUserId { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class RoleAssignmentHistory : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string UserId { get; set; }
    public required string RoleName { get; set; }
    public required string Action { get; set; }
    public required string ActorUserId { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AuditEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? TenantId { get; set; }
    public string? ActorUserId { get; set; }
    public string ActorType { get; set; } = "User";
    public required string ModuleCode { get; set; }
    public required string EntityType { get; set; }
    public string? EntityId { get; set; }
    public required string Action { get; set; }
    public string Outcome { get; set; } = "Succeeded";
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? CorrelationId { get; set; }
    public string? RequestId { get; set; }
    public string? Reason { get; set; }
    public string? SourceIpHash { get; set; }
    public string? UserAgent { get; set; }
    public string? SafeDetailsJson { get; set; }
}

public sealed class AuditEventDetail
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AuditEventId { get; set; }
    public required string FieldName { get; set; }
    public string? BeforeValue { get; set; }
    public string? AfterValue { get; set; }
    public bool WasRedacted { get; set; }
}

public sealed class AuditIntegrityRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? TenantId { get; set; }
    public Guid AuditEventId { get; set; }
    public string? PreviousHash { get; set; }
    public required string EventHash { get; set; }
    public required string KeyId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AuditOutbox
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AuditEventId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? DeliveredAtUtc { get; set; }
    public int AttemptCount { get; set; }
    public string? LastErrorCode { get; set; }
}

public sealed class AuditExportRecord : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string ActorUserId { get; set; }
    public required string ExportType { get; set; }
    public string? FilterSnapshotJson { get; set; }
    public string? FileSha256 { get; set; }
    public string? StorageKey { get; set; }
    public string Outcome { get; set; } = "Succeeded";
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ApprovalPolicy : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string Code { get; set; }
    public required string ModuleCode { get; set; }
    public required string ActionCode { get; set; }
    public bool IsEnabled { get; set; } = true;
    public int CurrentVersion { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string UpdatedByUserId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ApprovalPolicyVersion : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid PolicyId { get; set; }
    public int Version { get; set; }
    public decimal? AmountThreshold { get; set; }
    public string StepsJson { get; set; } = "[]";
    public DateTimeOffset EffectiveFromUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? EffectiveToUtc { get; set; }
    public required string CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ApprovalRequest : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid PolicyVersionId { get; set; }
    public required string ModuleCode { get; set; }
    public required string ActionCode { get; set; }
    public required string SourceEntityType { get; set; }
    public required string SourceEntityId { get; set; }
    public string? ExpectedRowVersion { get; set; }
    public string SourceSnapshotJson { get; set; } = "{}";
    public decimal? Amount { get; set; }
    public ApprovalRequestState State { get; set; } = ApprovalRequestState.Pending;
    public required string RequestedByUserId { get; set; }
    public required string IdempotencyKey { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ApprovalStep : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid ApprovalRequestId { get; set; }
    public int StepNumber { get; set; }
    public string RequiredRoleName { get; set; } = "Owner";
    public string? RequiredPermissionCode { get; set; }
    public int RequiredApprovals { get; set; } = 1;
    public int ApprovalCount { get; set; }
    public bool IsComplete { get; set; }
}

public sealed class ApprovalDecision : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid ApprovalRequestId { get; set; }
    public Guid ApprovalStepId { get; set; }
    public ApprovalDecisionType Decision { get; set; }
    public required string ActorUserId { get; set; }
    public required string Reason { get; set; }
    public DateTimeOffset DecidedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ApprovalHistory : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid ApprovalRequestId { get; set; }
    public required string Action { get; set; }
    public required string ActorUserId { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SecurityEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? TenantId { get; set; }
    public string? ActorUserId { get; set; }
    public required string EventCode { get; set; }
    public required string Outcome { get; set; }
    public SecuritySeverity Severity { get; set; }
    public string? SubjectHash { get; set; }
    public string? CorrelationId { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? SafeDetailsJson { get; set; }
}

public sealed class SecurityPolicy
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? TenantId { get; set; }
    public required string RuleCode { get; set; }
    public bool IsEnabled { get; set; } = true;
    public SecuritySeverity Severity { get; set; } = SecuritySeverity.Medium;
    public int ThresholdCount { get; set; } = 5;
    public int WindowMinutes { get; set; } = 15;
    public int DeduplicationMinutes { get; set; } = 30;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string UpdatedByUserId { get; set; }
}

public sealed class SecurityAlert
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? TenantId { get; set; }
    public required string RuleCode { get; set; }
    public SecuritySeverity Severity { get; set; }
    public SecurityAlertState State { get; set; } = SecurityAlertState.Open;
    public required string DeduplicationKey { get; set; }
    public string Summary { get; set; } = "";
    public int EventCount { get; set; } = 1;
    public DateTimeOffset FirstSeenAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastSeenAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SecurityAlertReview
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AlertId { get; set; }
    public required string ActorUserId { get; set; }
    public required string Action { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SecurityNotificationPreference : ITenantOwnedEntity
{
    public Guid TenantId { get; set; }
    public required string UserId { get; set; }
    public bool InAppEnabled { get; set; } = true;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>A time-limited, read-only support session requested by a platform administrator and approved by the tenant Owner.</summary>
public sealed class PlatformSupportAccessRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string RequestedByUserId { get; set; }
    public required string RequestReason { get; set; }
    public PlatformSupportAccessState State { get; set; } = PlatformSupportAccessState.PendingApproval;
    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public string? DecidedByUserId { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public string? DecisionReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class DataRetentionPolicy
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? TenantId { get; set; }
    public required string RecordCategory { get; set; }
    public int RetainForDays { get; set; }
    public int ArchiveForDays { get; set; }
    public string ArchiveDestinationCode { get; set; } = "ExternalArchive";
    public bool RequiresSecondApprovalToReduce { get; set; } = true;
    public bool IsEnabled { get; set; } = true;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string UpdatedByUserId { get; set; }
}

public sealed class LegalHoldRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? TenantId { get; set; }
    public required string RecordCategory { get; set; }
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public required string HoldReference { get; set; }
    public required string Reason { get; set; }
    public required string PlacedByUserId { get; set; }
    public DateTimeOffset PlacedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReleasedByUserId { get; set; }
    public DateTimeOffset? ReleasedAtUtc { get; set; }
    public string? ReleaseReason { get; set; }
}

public sealed class RetentionExecutionHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string RecordCategory { get; set; }
    public string? TenantId { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public int ArchivedCount { get; set; }
    public int DeletedCount { get; set; }
    public int HeldCount { get; set; }
    public string Outcome { get; set; } = "Running";
    public string? ErrorCode { get; set; }
}

public sealed class ComplianceControl
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Code { get; set; }
    public required string Domain { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public string AssessmentType { get; set; } = "SelfAssessment";
    public bool IsEnabled { get; set; } = true;
}

public sealed class TenantComplianceControl : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid ControlId { get; set; }
    public string? OwnerUserId { get; set; }
    public ComplianceState State { get; set; } = ComplianceState.NotStarted;
    public DateOnly? ReviewDueDate { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ComplianceEvidence : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid ControlId { get; set; }
    public string? StorageKey { get; set; }
    public required string FileName { get; set; }
    public required string Sha256 { get; set; }
    public string? Description { get; set; }
    public required string UploadedByUserId { get; set; }
    public DateTimeOffset UploadedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? RetainUntilUtc { get; set; }
}

public sealed class ComplianceReview : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid ControlId { get; set; }
    public EvidenceReviewState State { get; set; }
    public required string ReviewerUserId { get; set; }
    public required string Reason { get; set; }
    public DateTimeOffset ReviewedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ComplianceFinding : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid ControlId { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public string Severity { get; set; } = "Medium";
    public string State { get; set; } = "Open";
    public required string CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ComplianceRemediation : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FindingId { get; set; }
    public required string ActionDescription { get; set; }
    public string? AssignedToUserId { get; set; }
    public DateOnly? DueDate { get; set; }
    public string State { get; set; } = "Open";
    public required string UpdatedByUserId { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class BackupJobRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? TenantId { get; set; }
    public required string ProviderCode { get; set; }
    public required string ExternalJobId { get; set; }
    public BackupOutcome Outcome { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public long? SizeBytes { get; set; }
    public string? ErrorCode { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class BackupVerification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BackupJobRecordId { get; set; }
    public required string VerificationType { get; set; }
    public bool Succeeded { get; set; }
    public string? ContentHash { get; set; }
    public required string VerifiedBy { get; set; }
    public DateTimeOffset VerifiedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? EvidenceReference { get; set; }
}

public sealed class RestoreTestRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? TenantId { get; set; }
    public Guid? BackupJobRecordId { get; set; }
    public RestoreTestOutcome Outcome { get; set; } = RestoreTestOutcome.Planned;
    public string? RecoveryPointUtc { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public string? EvidenceReference { get; set; }
    public string? Reason { get; set; }
    public required string RecordedByUserId { get; set; }
}

public sealed class RecoveryIncident
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? TenantId { get; set; }
    public required string IncidentReference { get; set; }
    public string State { get; set; } = "Open";
    public string? RecoveryPointObjective { get; set; }
    public string? RecoveryTimeObjective { get; set; }
    public required string Summary { get; set; }
    public DateTimeOffset OpenedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ClosedAtUtc { get; set; }
    public required string OpenedByUserId { get; set; }
}
