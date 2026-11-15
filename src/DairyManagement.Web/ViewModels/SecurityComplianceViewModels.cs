using DairyManagement.Core.Contracts;

namespace DairyManagement.Web.ViewModels;

public sealed record ApprovalAdministrationViewModel(IReadOnlyList<ApprovalPolicyView> Policies,
    IReadOnlyList<ApprovalRequestView> Requests);
public sealed record ComplianceAdministrationViewModel(IReadOnlyList<ComplianceControlView> Controls,
    IReadOnlyList<ComplianceEvidenceView> Evidence, IReadOnlyList<ComplianceFindingView> Findings);
public sealed record BackupAdministrationViewModel(BackupStatusView Status,
    IReadOnlyList<RestoreTestView> RestoreTests, IReadOnlyList<BackupVerificationView> Verifications);
public sealed record RetentionAdministrationViewModel(IReadOnlyList<RetentionPolicyView> Policies,
    IReadOnlyList<LegalHoldView> LegalHolds, IReadOnlyList<RetentionExecutionView> Executions);
public sealed class TenantPermissionChangeViewModel
{
    public string ChangeType { get; set; } = "RolePermission";
    public string? RoleName { get; set; }
    public string? TargetUserId { get; set; }
    public string PermissionCode { get; set; } = "";
    public int Effect { get; set; } = 1;
    public string ScopeType { get; set; } = "Tenant";
    public Guid? ScopeId { get; set; }
    public string Reason { get; set; } = "";
}
public sealed class ApprovalPolicyFormViewModel
{
    public string Code { get; set; } = "";
    public string ModuleCode { get; set; } = "";
    public string ActionCode { get; set; } = "";
    public bool IsEnabled { get; set; } = true;
    public decimal? AmountThreshold { get; set; }
    public string StepsJson { get; set; } = "[{\"requiredRoleName\":\"Owner\",\"requiredApprovals\":1}]";
}
public sealed class ComplianceEvidenceUploadViewModel
{
    public Guid ControlId { get; set; }
    public string? Description { get; set; }
    public Microsoft.AspNetCore.Http.IFormFile? File { get; set; }
}
public sealed record SecurityDashboardViewModel(int OpenAlertCount, int PendingApprovalCount,
    int OpenFindingCount, int RecentAuditCount, BackupStatusView BackupStatus);
