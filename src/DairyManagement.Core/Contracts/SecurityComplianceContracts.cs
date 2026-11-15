using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record PermissionDefinitionView(string Code, string ModuleCode, string DisplayName, string? Description,
    bool IsSensitive, bool IsPlatformPermission, bool IsEnabled);
public sealed record TenantRoleView(Guid? Id, string Code, string DisplayName, string RoleName, bool IsBuiltIn,
    bool IsActive, int PermissionCount);
public sealed record CreateTenantRoleCommand([Required, StringLength(50, MinimumLength = 2)] string Code,
    [Required, StringLength(100, MinimumLength = 2)] string DisplayName, [StringLength(500)] string? Description);
public sealed record TenantRoleAssignmentCommand(string UserId, Guid TenantRoleId, bool Assign,
    [Required, StringLength(1000, MinimumLength = 5)] string Reason);
public sealed record PermissionChangeView(Guid Id, string ChangeType, string? RoleName, string? TargetUserId,
    string PermissionCode, PermissionEffect Effect, string ScopeType, Guid? ScopeId, PermissionChangeState State,
    string Reason, string RequestedByUserId, DateTimeOffset RequestedAtUtc, string? ReviewedByUserId,
    DateTimeOffset? ReviewedAtUtc, string? ReviewReason);
public sealed record PermissionChangeCommand(
    [Required, StringLength(40)] string ChangeType,
    [StringLength(100)] string? RoleName,
    [StringLength(450)] string? TargetUserId,
    [Required, StringLength(120)] string PermissionCode,
    PermissionEffect Effect,
    [Required, RegularExpression("^(Tenant|Centre|Route)$")] string ScopeType,
    Guid? ScopeId,
    [Required, StringLength(1000, MinimumLength = 5)] string Reason);
public sealed record PermissionChangeReviewCommand(bool Approve,
    [Required, StringLength(1000, MinimumLength = 5)] string Reason);
public sealed record UserPermissionView(string PermissionCode, string Source, string Effect, string ScopeType, Guid? ScopeId,
    DateTimeOffset? ExpiresAtUtc);

public sealed record AuditEventView(Guid Id, Guid? TenantId, string? ActorUserId, string ActorType, string ModuleCode,
    string EntityType, string? EntityId, string Action, string Outcome, DateTimeOffset OccurredAtUtc,
    string? CorrelationId, string? RequestId, string? Reason, string? SafeDetailsJson);
public sealed record AuditEventPage(IReadOnlyList<AuditEventView> Items, int Page, int PageSize, int TotalCount);
public sealed record AuditIntegrityStatus(bool IsValid, int CheckedEventCount, string? LastVerifiedHash,
    Guid? FirstInvalidEventId, string Message);

public sealed record ApprovalStepDefinition([Required, StringLength(100)] string RequiredRoleName,
    [StringLength(120)] string? RequiredPermissionCode, [Range(1, 10)] int RequiredApprovals = 1);
public sealed record SaveApprovalPolicyCommand([Required, StringLength(80)] string Code,
    [Required, StringLength(60)] string ModuleCode, [Required, StringLength(100)] string ActionCode,
    bool IsEnabled, decimal? AmountThreshold, IReadOnlyList<ApprovalStepDefinition> Steps);
public sealed record ApprovalPolicyView(Guid Id, string Code, string ModuleCode, string ActionCode,
    bool IsEnabled, int CurrentVersion, decimal? AmountThreshold, IReadOnlyList<ApprovalStepDefinition> Steps);
public sealed record RequestApprovalCommand(Guid PolicyId, [Required, StringLength(100)] string SourceEntityType,
    [Required, StringLength(100)] string SourceEntityId, [StringLength(100)] string? ExpectedRowVersion,
    [Required, StringLength(100)] string IdempotencyKey, decimal? Amount,
    [Required, StringLength(1000, MinimumLength = 5)] string Reason,
    [Required, StringLength(8000)] string SourceSnapshotJson);
public sealed record DecideApprovalCommand(bool Approve, [Required, StringLength(1000, MinimumLength = 3)] string Reason);
public sealed record CancelApprovalCommand([Required, StringLength(1000, MinimumLength = 3)] string Reason);
public sealed record ApprovalRequestView(Guid Id, string ModuleCode, string ActionCode, string SourceEntityType,
    string SourceEntityId, ApprovalRequestState State, string RequestedByUserId, string Reason,
    DateTimeOffset RequestedAtUtc, DateTimeOffset ExpiresAtUtc, int CurrentStep, int StepCount,
    decimal? Amount, string SourceSnapshotJson);

public sealed record SecurityEventView(Guid Id, Guid? TenantId, string? ActorUserId, string EventCode, string Outcome,
    SecuritySeverity Severity, DateTimeOffset OccurredAtUtc, string? CorrelationId);
public sealed record SecurityAlertView(Guid Id, Guid? TenantId, string RuleCode, SecuritySeverity Severity,
    SecurityAlertState State, string Summary, int EventCount, DateTimeOffset FirstSeenAtUtc, DateTimeOffset LastSeenAtUtc);
public sealed record SecurityAlertReviewCommand(SecurityAlertState State,
    [Required, StringLength(1000, MinimumLength = 3)] string Reason);
public sealed record SecurityPolicyView(Guid Id, Guid? TenantId, string RuleCode, bool IsEnabled,
    SecuritySeverity Severity, int ThresholdCount, int WindowMinutes, int DeduplicationMinutes,
    DateTimeOffset UpdatedAtUtc, string UpdatedByUserId);
public sealed record SaveSecurityPolicyCommand([Required, StringLength(100)] string RuleCode, bool IsEnabled,
    SecuritySeverity Severity, [Range(1, 1000)] int ThresholdCount, [Range(1, 10080)] int WindowMinutes,
    [Range(1, 10080)] int DeduplicationMinutes, [Required, StringLength(1000, MinimumLength = 5)] string Reason);
public sealed record CreatePlatformSupportAccessCommand(Guid TenantId,
    [Required, StringLength(1000, MinimumLength = 10)] string Reason);
public sealed record ReviewPlatformSupportAccessCommand(bool Approve,
    [Required, StringLength(1000, MinimumLength = 5)] string Reason);
public sealed record RevokePlatformSupportAccessCommand(
    [Required, StringLength(1000, MinimumLength = 5)] string Reason);
public sealed record PlatformSupportAccessRequestView(Guid Id, Guid TenantId, string DairyName, string TenantCode,
    string RequestedByUserId, string RequestReason, PlatformSupportAccessState State, DateTimeOffset RequestedAtUtc,
    DateTimeOffset ExpiresAtUtc, string? DecidedByUserId, DateTimeOffset? DecidedAtUtc, string? DecisionReason);
public sealed record PlatformSupportTenantSummary(Guid RequestId, Guid TenantId, string DairyName, string TenantCode,
    int FarmerCount, int CollectorCount, int CollectionsLast7Days, DateTimeOffset AccessExpiresAtUtc);
public sealed record RecordSecurityEventCommand(Guid? TenantId, string? ActorUserId,
    [Required, StringLength(100)] string EventCode, [Required, StringLength(40)] string Outcome,
    SecuritySeverity Severity, string? SubjectIdentifier);

public sealed record ComplianceControlView(Guid Id, string Code, string Domain, string Title, string? Description,
    string AssessmentType, ComplianceState State, string? OwnerUserId, DateOnly? ReviewDueDate);
public sealed record ReviewComplianceControlCommand(Guid ControlId, ComplianceState State,
    [Required, StringLength(1000, MinimumLength = 3)] string Reason);
public sealed record CreateComplianceEvidenceCommand(Guid EvidenceId, Guid ControlId, [Required, StringLength(255)] string FileName,
    [Required, StringLength(64, MinimumLength = 64)] string Sha256, [StringLength(1000)] string? Description,
    [StringLength(500)] string? StorageKey);
public sealed record ComplianceEvidenceView(Guid Id, Guid ControlId, string FileName, string Sha256,
    string? Description, string UploadedByUserId, DateTimeOffset UploadedAtUtc, DateTimeOffset? RetainUntilUtc);
public sealed record ComplianceEvidenceDownload(Stream Content, string FileName, string Sha256);
public sealed record CreateComplianceFindingCommand(Guid ControlId, [Required, StringLength(200)] string Title,
    [Required, StringLength(2000, MinimumLength = 5)] string Description,
    [Required, RegularExpression("^(Low|Medium|High|Critical)$")] string Severity);
public sealed record ComplianceFindingView(Guid Id, Guid ControlId, string Title, string Description, string Severity,
    string State, string CreatedByUserId, DateTimeOffset CreatedAtUtc);
public sealed record ComplianceReportView(DateTimeOffset GeneratedAtUtc, int ControlsTotal, int ControlsNotStarted,
    int ControlsInProgress, int ControlsReadyForReview, int ControlsAccepted, int ControlsWithFindings,
    int OverdueReviews, int EvidenceCount, int OpenFindingCount, int HighOrCriticalFindingCount);
public sealed record UpdateComplianceRemediationCommand(Guid FindingId,
    [Required, StringLength(2000, MinimumLength = 5)] string ActionDescription,
    [StringLength(450)] string? AssignedToUserId, DateOnly? DueDate, [Required, StringLength(30)] string State);

public sealed record BackupStatusView(string ProviderCode, Guid? TenantId, DateTimeOffset? LastSucceededAtUtc,
    DateTimeOffset? LastReceivedAtUtc, BackupOutcome? LatestOutcome, int RecentFailures,
    IReadOnlyList<BackupJobRecordView> RecentJobs);
public sealed record BackupJobRecordView(Guid Id, string ProviderCode, string ExternalJobId, BackupOutcome Outcome,
    DateTimeOffset StartedAtUtc, DateTimeOffset? CompletedAtUtc, long? SizeBytes, string? ErrorCode,
    DateTimeOffset ReceivedAtUtc);
public sealed record BackupVerificationView(Guid Id, Guid BackupJobRecordId, string VerificationType,
    bool Succeeded, string? ContentHash, string VerifiedBy, DateTimeOffset VerifiedAtUtc, string? EvidenceReference);
public sealed record RestoreTestView(Guid Id, Guid? TenantId, Guid? BackupJobRecordId, RestoreTestOutcome Outcome,
    DateTimeOffset StartedAtUtc, DateTimeOffset? CompletedAtUtc, string? EvidenceReference, string? Reason, string RecordedByUserId);
public sealed record CreateBackupVerificationCommand(Guid BackupJobRecordId,
    [Required, StringLength(80)] string VerificationType, bool Succeeded,
    [StringLength(128)] string? ContentHash, [StringLength(500)] string? EvidenceReference);
public sealed record CreateBackupRecordCommand(Guid? TenantId, [Required, StringLength(80)] string ProviderCode,
    [Required, StringLength(200)] string ExternalJobId, BackupOutcome Outcome, DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc, long? SizeBytes, [StringLength(100)] string? ErrorCode);
public sealed record CreateRestoreTestCommand(Guid? TenantId, Guid? BackupJobRecordId, RestoreTestOutcome Outcome,
    DateTimeOffset StartedAtUtc, DateTimeOffset? CompletedAtUtc, [StringLength(500)] string? EvidenceReference,
    [Required, StringLength(1000, MinimumLength = 5)] string Reason);
public sealed record RetentionPolicyView(Guid Id, Guid? TenantId, string RecordCategory, int RetainForDays,
    int ArchiveForDays, string ArchiveDestinationCode, bool RequiresSecondApprovalToReduce, bool IsEnabled,
    DateTimeOffset UpdatedAtUtc, string UpdatedByUserId);
public sealed record SaveRetentionPolicyCommand(Guid? TenantId, [Required, StringLength(100)] string RecordCategory,
    [Range(1, 36500)] int RetainForDays, [Range(0, 36500)] int ArchiveForDays,
    [Required, StringLength(100)] string ArchiveDestinationCode, bool IsEnabled,
    [Required, StringLength(1000, MinimumLength = 5)] string Reason);
public sealed record PlaceLegalHoldCommand(Guid? TenantId, [Required, StringLength(100)] string RecordCategory,
    [StringLength(100)] string? EntityType, [StringLength(100)] string? EntityId,
    [Required, StringLength(100)] string HoldReference, [Required, StringLength(1000, MinimumLength = 5)] string Reason);
public sealed record ReleaseLegalHoldCommand(Guid HoldId,
    [Required, StringLength(1000, MinimumLength = 5)] string Reason);
public sealed record LegalHoldView(Guid Id, Guid? TenantId, string RecordCategory, string? EntityType, string? EntityId,
    string HoldReference, string Reason, string PlacedByUserId, DateTimeOffset PlacedAtUtc,
    string? ReleasedByUserId, DateTimeOffset? ReleasedAtUtc, string? ReleaseReason);
public sealed record RetentionExecutionView(Guid Id, string RecordCategory, string? TenantId,
    DateTimeOffset StartedAtUtc, DateTimeOffset? CompletedAtUtc, int ArchivedCount, int DeletedCount,
    int HeldCount, string Outcome, string? ErrorCode);

public interface ISecurityComplianceService
{
    Task<IReadOnlyList<PermissionDefinitionView>> GetPermissionCatalogAsync(CancellationToken ct);
    Task<IReadOnlyList<TenantRoleView>> GetTenantRolesAsync(CancellationToken ct);
    Task<Guid> CreateTenantRoleAsync(CreateTenantRoleCommand command, CancellationToken ct);
    Task DeactivateTenantRoleAsync(Guid roleId, CancellationToken ct);
    Task<Guid> RequestTenantRoleAssignmentAsync(TenantRoleAssignmentCommand command, CancellationToken ct);
    Task<Guid> RequestPermissionChangeAsync(PermissionChangeCommand command, CancellationToken ct);
    Task<IReadOnlyList<PermissionChangeView>> GetPermissionChangesAsync(bool pendingOnly, CancellationToken ct);
    Task ReviewPermissionChangeAsync(Guid requestId, PermissionChangeReviewCommand command, CancellationToken ct);
    Task<IReadOnlyList<UserPermissionView>> GetUserPermissionsAsync(string userId, CancellationToken ct);
    Task<bool> HasPermissionAsync(string permissionCode, string? scopeType, Guid? scopeId, CancellationToken ct);
    Task<AuditEventPage> SearchAuditEventsAsync(string? moduleCode, string? action, DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc, int page, int pageSize, CancellationToken ct);
    Task<AuditEventView?> GetAuditEventAsync(Guid eventId, CancellationToken ct);
    Task<AuditIntegrityStatus> VerifyAuditIntegrityAsync(CancellationToken ct);
    Task<ApprovalPolicyView> SaveApprovalPolicyAsync(SaveApprovalPolicyCommand command, CancellationToken ct);
    Task<IReadOnlyList<ApprovalPolicyView>> GetApprovalPoliciesAsync(CancellationToken ct);
    Task<Guid> RequestApprovalAsync(RequestApprovalCommand command, CancellationToken ct);
    Task<IReadOnlyList<ApprovalRequestView>> GetApprovalRequestsAsync(bool pendingOnly, CancellationToken ct);
    Task DecideApprovalAsync(Guid requestId, DecideApprovalCommand command, CancellationToken ct);
    Task CancelApprovalAsync(Guid requestId, CancelApprovalCommand command, CancellationToken ct);
    Task<IReadOnlyList<SecurityEventView>> GetSecurityEventsAsync(int page, int pageSize, CancellationToken ct);
    Task RecordSecurityEventAsync(RecordSecurityEventCommand command, CancellationToken ct);
    Task<IReadOnlyList<SecurityAlertView>> GetSecurityAlertsAsync(bool openOnly, CancellationToken ct);
    Task<IReadOnlyList<SecurityPolicyView>> GetSecurityPoliciesAsync(CancellationToken ct);
    Task SaveSecurityPolicyAsync(SaveSecurityPolicyCommand command, CancellationToken ct);
    Task<Guid> RequestPlatformSupportAccessAsync(CreatePlatformSupportAccessCommand command, CancellationToken ct);
    Task<IReadOnlyList<PlatformSupportAccessRequestView>> GetPlatformSupportAccessRequestsAsync(bool pendingOnly, CancellationToken ct);
    Task ReviewPlatformSupportAccessAsync(Guid requestId, ReviewPlatformSupportAccessCommand command, CancellationToken ct);
    Task RevokePlatformSupportAccessAsync(Guid requestId, RevokePlatformSupportAccessCommand command, CancellationToken ct);
    Task<PlatformSupportTenantSummary> GetPlatformSupportTenantSummaryAsync(Guid requestId, CancellationToken ct);
    Task ReviewSecurityAlertAsync(Guid alertId, SecurityAlertReviewCommand command, CancellationToken ct);
    Task<IReadOnlyList<ComplianceControlView>> GetComplianceControlsAsync(CancellationToken ct);
    Task<ComplianceReportView> GetComplianceReportAsync(CancellationToken ct);
    Task ReviewComplianceControlAsync(ReviewComplianceControlCommand command, CancellationToken ct);
    Task<Guid> AddComplianceEvidenceAsync(CreateComplianceEvidenceCommand command, CancellationToken ct);
    Task<IReadOnlyList<ComplianceEvidenceView>> GetComplianceEvidenceAsync(Guid? controlId, CancellationToken ct);
    Task<ComplianceEvidenceDownload?> OpenComplianceEvidenceAsync(Guid evidenceId, CancellationToken ct);
    Task<Guid> CreateComplianceFindingAsync(CreateComplianceFindingCommand command, CancellationToken ct);
    Task<IReadOnlyList<ComplianceFindingView>> GetComplianceFindingsAsync(bool openOnly, CancellationToken ct);
    Task SaveComplianceRemediationAsync(UpdateComplianceRemediationCommand command, CancellationToken ct);
    Task<BackupStatusView> GetBackupStatusAsync(Guid? tenantId, CancellationToken ct);
    Task RecordBackupJobAsync(CreateBackupRecordCommand command, CancellationToken ct);
    Task RecordBackupVerificationAsync(CreateBackupVerificationCommand command, CancellationToken ct);
    Task<IReadOnlyList<BackupVerificationView>> GetBackupVerificationsAsync(Guid backupJobRecordId, CancellationToken ct);
    Task RecordRestoreTestAsync(CreateRestoreTestCommand command, CancellationToken ct);
    Task<IReadOnlyList<RestoreTestView>> GetRestoreTestsAsync(Guid? tenantId, CancellationToken ct);
    Task<IReadOnlyList<RetentionPolicyView>> GetRetentionPoliciesAsync(CancellationToken ct);
    Task SaveRetentionPolicyAsync(SaveRetentionPolicyCommand command, CancellationToken ct);
    Task<IReadOnlyList<LegalHoldView>> GetLegalHoldsAsync(CancellationToken ct);
    Task PlaceLegalHoldAsync(PlaceLegalHoldCommand command, CancellationToken ct);
    Task ReleaseLegalHoldAsync(ReleaseLegalHoldCommand command, CancellationToken ct);
    Task<IReadOnlyList<RetentionExecutionView>> GetRetentionExecutionsAsync(CancellationToken ct);
}
