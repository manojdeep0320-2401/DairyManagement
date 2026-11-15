using System.Security.Cryptography;
using System.Text.Json;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Web.Controllers;

[Authorize(Roles = DairyRoles.Owner)]
[DairyManagement.Core.Security.SaasFeature("CORE_OPERATIONS")]
public sealed class SecurityComplianceController(ISecurityComplianceService security,
    IComplianceEvidenceStorage evidenceStorage, ApplicationDbContext db, ITenantContext tenant) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var alerts = await security.GetSecurityAlertsAsync(true, ct);
        var approvals = await security.GetApprovalRequestsAsync(true, ct);
        var findings = await security.GetComplianceFindingsAsync(true, ct);
        var audit = await security.SearchAuditEventsAsync(null, null, DateTimeOffset.UtcNow.AddDays(-7),
            null, 1, 100, ct);
        var backups = await security.GetBackupStatusAsync(tenant.TenantId, ct);
        return View(new SecurityDashboardViewModel(alerts.Count, approvals.Count, findings.Count, audit.TotalCount, backups));
    }

    public async Task<IActionResult> Permissions(CancellationToken ct)
    {
        var catalog = await security.GetPermissionCatalogAsync(ct);
        var tenantId = tenant.TenantId!.Value;
        ViewBag.Roles = await security.GetTenantRolesAsync(ct);
        ViewBag.RoleGrants = await db.TenantRolePermissions.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.IsGranted).Select(x => new { x.RoleName, x.PermissionCode }).ToListAsync(ct);
        return View(catalog);
    }

    [HttpPost]
    public async Task<IActionResult> CreateTenantRole(CreateTenantRoleCommand command, CancellationToken ct)
    {
        try { await security.CreateTenantRoleAsync(command, ct); TempData["Status"] = "Tenant role created. Add permissions through a second-owner approval request."; }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Permissions));
    }

    [HttpPost]
    public async Task<IActionResult> DeactivateTenantRole(Guid id, CancellationToken ct)
    {
        try { await security.DeactivateTenantRoleAsync(id, ct); TempData["Status"] = "Tenant role deactivated."; }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Permissions));
    }

    [HttpPost]
    public async Task<IActionResult> RequestTenantRoleAssignment(TenantRoleAssignmentCommand command, CancellationToken ct)
    {
        try
        {
            await security.RequestTenantRoleAssignmentAsync(command, ct);
            TempData["Status"] = "Role membership request submitted for review by a different Owner.";
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Permissions));
    }

    [HttpPost]
    public async Task<IActionResult> RequestPermissionChange(TenantPermissionChangeViewModel model, CancellationToken ct)
    {
        try
        {
            await security.RequestPermissionChangeAsync(new PermissionChangeCommand(model.ChangeType,
                model.ChangeType == "UserOverride" ? null : Clean(model.RoleName),
                model.ChangeType == "RolePermission" ? null : Clean(model.TargetUserId), model.PermissionCode,
                (PermissionEffect)model.Effect, model.ScopeType,
                model.ScopeId, model.Reason), ct);
            TempData["Status"] = "Permission change submitted for review by a different Owner.";
            return RedirectToAction(nameof(PermissionChanges));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException)
        { TempData["Error"] = ex.Message; return RedirectToAction(nameof(Permissions)); }
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public async Task<IActionResult> PermissionChanges(bool pendingOnly = false, CancellationToken ct = default)
        => View(await security.GetPermissionChangesAsync(pendingOnly, ct));

    [HttpPost]
    public async Task<IActionResult> ReviewPermissionChange(Guid id, bool approve, string reason, CancellationToken ct)
    {
        try
        {
            await security.ReviewPermissionChangeAsync(id, new PermissionChangeReviewCommand(approve, reason), ct);
            TempData["Status"] = approve ? "Permission change approved." : "Permission change rejected.";
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(PermissionChanges), new { pendingOnly = true });
    }

    public async Task<IActionResult> Audit(string? moduleCode, string? action, DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc, int page = 1, CancellationToken ct = default)
    {
        ViewBag.ModuleCode = moduleCode; ViewBag.Action = action;
        ViewBag.FromUtc = fromUtc?.ToString("yyyy-MM-dd"); ViewBag.ToUtc = toUtc?.ToString("yyyy-MM-dd");
        ViewBag.Integrity = await security.VerifyAuditIntegrityAsync(ct);
        return View(await security.SearchAuditEventsAsync(moduleCode, action, fromUtc, toUtc, page, 50, ct));
    }

    [HttpGet]
    public async Task<IActionResult> AuditEvent(Guid id, CancellationToken ct)
    {
        var item = await security.GetAuditEventAsync(id, ct);
        return item is null ? NotFound() : View(item);
    }

    [HttpPost]
    public async Task<IActionResult> ExportAudit(string? moduleCode, string? action, DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc, CancellationToken ct)
    {
        if (!await security.HasPermissionAsync("Audit.Export", "Tenant", null, ct)) return Forbid();
        var result = await security.SearchAuditEventsAsync(moduleCode, action, fromUtc, toUtc, 1, 100, ct);
        var rows = result.Items.Select(x => new { x.OccurredAtUtc, x.TenantId, x.ActorUserId, x.ModuleCode,
            x.EntityType, x.EntityId, x.Action, x.Outcome, x.CorrelationId }).ToArray();
        var bytes = System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(rows));
        db.AuditExportRecords.Add(new AuditExportRecord
        {
            TenantId = tenant.TenantId!.Value, ActorUserId = tenant.UserId!,
            ExportType = "AuditEventsJson", FilterSnapshotJson = JsonSerializer.Serialize(new { moduleCode, action, fromUtc, toUtc }),
            FileSha256 = Convert.ToHexString(SHA256.HashData(bytes))
        });
        var auditEvent = new AuditEvent
        {
            TenantId = tenant.TenantId, ActorUserId = tenant.UserId, ActorType = "User", ModuleCode = "Audit",
            EntityType = "AuditExport", Action = "Exported", Outcome = "Succeeded",
            SafeDetailsJson = JsonSerializer.Serialize(new { Rows = result.Items.Count, moduleCode, action })
        };
        db.AuditEvents.Add(auditEvent);
        db.AuditOutbox.Add(new AuditOutbox { AuditEventId = auditEvent.Id });
        await security.RecordSecurityEventAsync(new RecordSecurityEventCommand(tenant.TenantId, tenant.UserId,
            "Export.Completed", "Succeeded", SecuritySeverity.Informational, tenant.UserId), ct);
        return File(bytes, "application/json", $"audit-events-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json");
    }

    public async Task<IActionResult> Approvals(CancellationToken ct)
    {
        var policies = await security.GetApprovalPoliciesAsync(ct);
        var requests = await security.GetApprovalRequestsAsync(false, ct);
        return View(new ApprovalAdministrationViewModel(policies, requests));
    }

    [HttpPost]
    public async Task<IActionResult> SaveApprovalPolicy(ApprovalPolicyFormViewModel model, CancellationToken ct)
    {
        try
        {
            var steps = JsonSerializer.Deserialize<List<ApprovalStepDefinition>>(model.StepsJson)
                ?? throw new InvalidOperationException("Enter a valid approval step list.");
            await security.SaveApprovalPolicyAsync(new SaveApprovalPolicyCommand(model.Code, model.ModuleCode,
                model.ActionCode, model.IsEnabled, model.AmountThreshold, steps), ct);
            TempData["Status"] = "A new approval policy version was saved.";
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or JsonException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Approvals));
    }

    [HttpPost]
    public async Task<IActionResult> DecideApproval(Guid id, bool approve, string reason, CancellationToken ct)
    {
        try
        {
            await security.DecideApprovalAsync(id, new DecideApprovalCommand(approve, reason), ct);
            TempData["Status"] = approve ? "Approval step recorded." : "Request rejected.";
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Approvals));
    }

    [HttpPost]
    public async Task<IActionResult> CancelApproval(Guid id, string reason, CancellationToken ct)
    {
        try
        {
            await security.CancelApprovalAsync(id, new CancelApprovalCommand(reason), ct);
            TempData["Status"] = "Approval request cancelled.";
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Approvals));
    }

    public async Task<IActionResult> Events(CancellationToken ct)
    {
        var events = await security.GetSecurityEventsAsync(1, 100, ct);
        var alerts = await security.GetSecurityAlertsAsync(false, ct);
        ViewBag.Alerts = alerts;
        ViewBag.SecurityPolicies = await security.GetSecurityPoliciesAsync(ct);
        return View(events);
    }

    public async Task<IActionResult> SupportAccess(CancellationToken ct)
        => View(await security.GetPlatformSupportAccessRequestsAsync(false, ct));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewSupportAccess(Guid id, bool approve, string reason, CancellationToken ct)
    {
        try
        {
            await security.ReviewPlatformSupportAccessAsync(id, new ReviewPlatformSupportAccessCommand(approve, reason), ct);
            TempData["Status"] = approve ? "Read-only support session approved for 30 minutes." : "Support request rejected.";
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(SupportAccess));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RevokeSupportAccess(Guid id, string reason, CancellationToken ct)
    {
        try
        {
            await security.RevokePlatformSupportAccessAsync(id, new RevokePlatformSupportAccessCommand(reason), ct);
            TempData["Status"] = "Support session revoked.";
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(SupportAccess));
    }

    [HttpPost]
    public async Task<IActionResult> SaveSecurityPolicy(SaveSecurityPolicyCommand command, CancellationToken ct)
    {
        try
        {
            await security.SaveSecurityPolicyAsync(command, ct);
            TempData["Status"] = "Security alert rule saved and audited.";
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Events));
    }

    [HttpPost]
    public async Task<IActionResult> ReviewAlert(Guid id, SecurityAlertState state, string reason, CancellationToken ct)
    {
        try
        {
            await security.ReviewSecurityAlertAsync(id, new SecurityAlertReviewCommand(state, reason), ct);
            TempData["Status"] = "Security alert review saved.";
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Events));
    }

    public async Task<IActionResult> Compliance(CancellationToken ct)
    {
        var controls = await security.GetComplianceControlsAsync(ct);
        var evidence = await security.GetComplianceEvidenceAsync(null, ct);
        var findings = await security.GetComplianceFindingsAsync(false, ct);
        ViewBag.Report = await security.GetComplianceReportAsync(ct);
        return View(new ComplianceAdministrationViewModel(controls, evidence, findings));
    }

    [HttpPost]
    public async Task<IActionResult> ReviewControl(Guid controlId, ComplianceState state, string reason, CancellationToken ct)
    {
        try
        {
            await security.ReviewComplianceControlAsync(new ReviewComplianceControlCommand(controlId, state, reason), ct);
            TempData["Status"] = "Compliance control review saved.";
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Compliance));
    }

    [HttpPost, RequestSizeLimit(26_214_400)]
    public async Task<IActionResult> UploadEvidence(ComplianceEvidenceUploadViewModel model, CancellationToken ct)
    {
        if (model.File is null || model.File.Length is <= 0 or > 25 * 1024 * 1024)
        {
            TempData["Error"] = "Choose a file between 1 byte and 25 MB.";
            return RedirectToAction(nameof(Compliance));
        }
        var tenantId = tenant.TenantId!.Value;
        var evidenceId = Guid.NewGuid();
        string? storageKey = null;
        try
        {
            await using var input = model.File.OpenReadStream();
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(input, ct));
            input.Position = 0;
            storageKey = await evidenceStorage.SaveAsync(tenantId, evidenceId, input, ct);
            await security.AddComplianceEvidenceAsync(new CreateComplianceEvidenceCommand(evidenceId, model.ControlId,
                Path.GetFileName(model.File.FileName), hash, model.Description, storageKey), ct);
            TempData["Status"] = "Encrypted compliance evidence uploaded.";
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException)
        {
            if (storageKey is not null) await evidenceStorage.DeleteAsync(storageKey, ct);
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Compliance));
    }

    [HttpGet]
    public async Task<IActionResult> DownloadEvidence(Guid id, CancellationToken ct)
    {
        var file = await security.OpenComplianceEvidenceAsync(id, ct);
        return file is null ? NotFound() : File(file.Content, "application/octet-stream", file.FileName);
    }

    [HttpPost]
    public async Task<IActionResult> CreateFinding(CreateComplianceFindingCommand command, CancellationToken ct)
    {
        try { await security.CreateComplianceFindingAsync(command, ct); TempData["Status"] = "Compliance finding created."; }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Compliance));
    }

    [HttpPost]
    public async Task<IActionResult> SaveRemediation(UpdateComplianceRemediationCommand command, CancellationToken ct)
    {
        try { await security.SaveComplianceRemediationAsync(command, ct); TempData["Status"] = "Remediation saved."; }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Compliance));
    }

    public async Task<IActionResult> Backups(CancellationToken ct)
    {
        var status = await security.GetBackupStatusAsync(tenant.TenantId, ct);
        var tests = await security.GetRestoreTestsAsync(tenant.TenantId, ct);
        var verifications = status.RecentJobs.Count > 0
            ? await security.GetBackupVerificationsAsync(status.RecentJobs[0].Id, ct)
            : Array.Empty<BackupVerificationView>();
        return View(new BackupAdministrationViewModel(status, tests, verifications));
    }

    [HttpPost]
    public async Task<IActionResult> RecordRestoreTest(CreateRestoreTestCommand command, CancellationToken ct)
    {
        try { await security.RecordRestoreTestAsync(command, ct); TempData["Status"] = "Restore test record saved."; }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Backups));
    }

    public async Task<IActionResult> Retention(CancellationToken ct)
    {
        var policies = await security.GetRetentionPoliciesAsync(ct);
        var holds = await security.GetLegalHoldsAsync(ct);
        var executions = await security.GetRetentionExecutionsAsync(ct);
        return View(new RetentionAdministrationViewModel(policies, holds, executions));
    }

    [HttpPost]
    public async Task<IActionResult> SaveRetentionPolicy(SaveRetentionPolicyCommand command, CancellationToken ct)
    {
        try { await security.SaveRetentionPolicyAsync(command, ct); TempData["Status"] = "Retention policy saved."; }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Retention));
    }

    [HttpPost]
    public async Task<IActionResult> PlaceLegalHold(PlaceLegalHoldCommand command, CancellationToken ct)
    {
        try { await security.PlaceLegalHoldAsync(command, ct); TempData["Status"] = "Legal hold placed."; }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Retention));
    }

    [HttpPost]
    public async Task<IActionResult> ReleaseLegalHold(Guid id, string reason, CancellationToken ct)
    {
        try { await security.ReleaseLegalHoldAsync(new ReleaseLegalHoldCommand(id, reason), ct); TempData["Status"] = "Legal hold released."; }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException)
        { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Retention));
    }
}
