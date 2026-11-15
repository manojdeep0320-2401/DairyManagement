using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize, Route("api/v1")]
public sealed class SecurityComplianceController(ISecurityComplianceService security, IComplianceEvidenceStorage evidenceStorage,
    ApplicationDbContext db, ITenantContext tenant) : ControllerBase
{
    [HttpGet("security/roles")]
    public async Task<IActionResult> Roles(CancellationToken ct)
    {
        try { return Ok(await security.GetTenantRolesAsync(ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("security/roles")]
    public async Task<IActionResult> CreateRole(CreateTenantRoleCommand command, CancellationToken ct)
    {
        try { var id = await security.CreateTenantRoleAsync(command, ct); return Created($"/api/v1/security/roles/{id}", new { id }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("security/roles/{id:guid}/deactivate")]
    public async Task<IActionResult> DeactivateRole(Guid id, CancellationToken ct)
    {
        try { await security.DeactivateTenantRoleAsync(id, ct); return NoContent(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
    }

    [HttpPost("security/roles/{id:guid}/memberships")]
    public async Task<IActionResult> RequestRoleMembership(Guid id, TenantRoleAssignmentCommand command, CancellationToken ct)
    {
        try
        {
            var request = await security.RequestTenantRoleAssignmentAsync(command with { TenantRoleId = id }, ct);
            return Accepted(new { id = request });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpGet("security/permissions")]
    public async Task<ActionResult<IReadOnlyList<PermissionDefinitionView>>> Permissions(CancellationToken ct)
        => Ok(await security.GetPermissionCatalogAsync(ct));

    [HttpPut("security/roles/{roleName}/permissions")]
    public async Task<IActionResult> RequestRolePermissionChange(string roleName, PermissionChangeCommand command, CancellationToken ct)
    {
        try
        {
            var request = command with { ChangeType = "RolePermission", RoleName = roleName, TargetUserId = null };
            var id = await security.RequestPermissionChangeAsync(request, ct);
            return Accepted(new { id, state = PermissionChangeState.Pending });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPut("security/roles/{id:guid}/permissions")]
    public async Task<IActionResult> RequestTenantRolePermissionChange(Guid id, PermissionChangeCommand command, CancellationToken ct)
    {
        var tenantId = tenant.TenantId;
        if (!tenantId.HasValue || tenant.IsPlatformAdmin) return Forbid();
        var role = await db.TenantRoles.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id
            && x.TenantId == tenantId && x.IsActive, ct);
        if (role is null) return NotFound();
        return await RequestRolePermissionChange(role.IdentityRoleName, command, ct);
    }

    [HttpGet("security/users/{userId}/permissions")]
    public async Task<IActionResult> UserPermissions(string userId, CancellationToken ct)
    {
        try { return Ok(await security.GetUserPermissionsAsync(userId, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
    }

    [HttpGet("security/permission-changes")]
    public async Task<IActionResult> PermissionChanges([FromQuery] bool pendingOnly = false, CancellationToken ct = default)
    {
        try { return Ok(await security.GetPermissionChangesAsync(pendingOnly, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("security/permission-changes")]
    public async Task<IActionResult> RequestPermissionChange(PermissionChangeCommand command, CancellationToken ct)
    {
        try { var id = await security.RequestPermissionChangeAsync(command, ct); return Accepted(new { id }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("security/permission-changes/{id:guid}/review")]
    public async Task<IActionResult> ReviewPermissionChange(Guid id, PermissionChangeReviewCommand command, CancellationToken ct)
    {
        try { await security.ReviewPermissionChangeAsync(id, command, ct); return NoContent(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
    }

    [HttpGet("audit/events")]
    public async Task<ActionResult<AuditEventPage>> AuditEvents([FromQuery] string? moduleCode, [FromQuery] string? action,
        [FromQuery] DateTimeOffset? fromUtc, [FromQuery] DateTimeOffset? toUtc,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        try { return Ok(await security.SearchAuditEventsAsync(moduleCode, action, fromUtc, toUtc, page, pageSize, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpGet("audit/events/{id:guid}")]
    public async Task<IActionResult> AuditEvent(Guid id, CancellationToken ct)
    {
        try { var item = await security.GetAuditEventAsync(id, ct); return item is null ? NotFound() : Ok(item); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("audit/integrity")]
    public async Task<IActionResult> AuditIntegrity(CancellationToken ct)
    {
        try { return Ok(await security.VerifyAuditIntegrityAsync(ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("audit/exports")]
    public async Task<IActionResult> ExportAudit([FromBody] AuditExportRequest request, CancellationToken ct)
    {
        if (!await security.HasPermissionAsync("Audit.Export", "Tenant", null, ct)) return Forbid();
        var page = await security.SearchAuditEventsAsync(request.ModuleCode, request.Action, request.FromUtc,
            request.ToUtc, 1, 100, ct);
        var csv = new StringBuilder("OccurredAtUtc,TenantId,ActorUserId,Module,EntityType,EntityId,Action,Outcome,CorrelationId\r\n");
        foreach (var row in page.Items)
            csv.Append(Csv(row.OccurredAtUtc.ToString("O"))).Append(',').Append(Csv(row.TenantId?.ToString()))
                .Append(',').Append(Csv(row.ActorUserId)).Append(',').Append(Csv(row.ModuleCode)).Append(',')
                .Append(Csv(row.EntityType)).Append(',').Append(Csv(row.EntityId)).Append(',').Append(Csv(row.Action))
                .Append(',').Append(Csv(row.Outcome)).Append(',').Append(Csv(row.CorrelationId)).Append("\r\n");
        var bytes = Encoding.UTF8.GetBytes(csv.ToString());
        var tenantId = tenant.TenantId ?? Guid.Empty;
        db.AuditExportRecords.Add(new AuditExportRecord
        {
            TenantId = tenantId, ActorUserId = tenant.UserId!, ExportType = "AuditEventsCsv",
            FilterSnapshotJson = JsonSerializer.Serialize(request), FileSha256 = Convert.ToHexString(SHA256.HashData(bytes))
        });
        var audit = new AuditEvent
        {
            TenantId = tenant.TenantId, ActorUserId = tenant.UserId, ActorType = "User", ModuleCode = "Audit",
            EntityType = "AuditExport", Action = "Exported", Outcome = "Succeeded",
            SafeDetailsJson = JsonSerializer.Serialize(new { Rows = page.Items.Count, request.ModuleCode, request.Action })
        };
        db.AuditEvents.Add(audit);
        db.AuditOutbox.Add(new AuditOutbox { AuditEventId = audit.Id });
        await security.RecordSecurityEventAsync(new RecordSecurityEventCommand(tenant.TenantId, tenant.UserId,
            "Export.Completed", "Succeeded", SecuritySeverity.Informational, tenant.UserId), ct);
        return File(bytes, "text/csv; charset=utf-8", $"audit-events-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv");
    }

    [HttpGet("approvals/policies")]
    public async Task<IActionResult> ApprovalPolicies(CancellationToken ct)
    {
        try { return Ok(await security.GetApprovalPoliciesAsync(ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("approvals/policies")]
    public async Task<IActionResult> SaveApprovalPolicy(SaveApprovalPolicyCommand command, CancellationToken ct)
    {
        try { return Ok(await security.SaveApprovalPolicyAsync(command, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpGet("approvals/requests")]
    public async Task<IActionResult> ApprovalRequests([FromQuery] bool pendingOnly = false, CancellationToken ct = default)
    {
        try { return Ok(await security.GetApprovalRequestsAsync(pendingOnly, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("approvals/requests")]
    public async Task<IActionResult> RequestApproval(RequestApprovalCommand command, CancellationToken ct)
    {
        try { var id = await security.RequestApprovalAsync(command, ct); return Accepted(new { id }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("approvals/requests/{id:guid}/approve")]
    public Task<IActionResult> Approve(Guid id, DecideApprovalCommand command, CancellationToken ct)
        => Decide(id, command with { Approve = true }, ct);
    [HttpPost("approvals/requests/{id:guid}/reject")]
    public Task<IActionResult> Reject(Guid id, DecideApprovalCommand command, CancellationToken ct)
        => Decide(id, command with { Approve = false }, ct);

    [HttpPost("approvals/requests/{id:guid}/cancel")]
    public async Task<IActionResult> CancelApproval(Guid id, CancelApprovalCommand command, CancellationToken ct)
    {
        try { await security.CancelApprovalAsync(id, command, ct); return NoContent(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
    }

    private async Task<IActionResult> Decide(Guid id, DecideApprovalCommand command, CancellationToken ct)
    {
        try { await security.DecideApprovalAsync(id, command, ct); return NoContent(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
    }

    [HttpGet("security/events")]
    public async Task<IActionResult> SecurityEvents([FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        try { return Ok(await security.GetSecurityEventsAsync(page, pageSize, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("security/alerts")]
    public async Task<IActionResult> SecurityAlerts([FromQuery] bool openOnly = true, CancellationToken ct = default)
    {
        try { return Ok(await security.GetSecurityAlertsAsync(openOnly, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("security/policies")]
    public async Task<IActionResult> SecurityPolicies(CancellationToken ct)
    {
        try { return Ok(await security.GetSecurityPoliciesAsync(ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPut("security/policies")]
    public async Task<IActionResult> SaveSecurityPolicy(SaveSecurityPolicyCommand command, CancellationToken ct)
    {
        try { await security.SaveSecurityPolicyAsync(command, ct); return NoContent(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("security/alerts/{id:guid}/review")]
    public async Task<IActionResult> ReviewSecurityAlert(Guid id, SecurityAlertReviewCommand command, CancellationToken ct)
    {
        try { await security.ReviewSecurityAlertAsync(id, command, ct); return NoContent(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
    }

    [HttpGet("security/platform-support-access/requests")]
    public async Task<IActionResult> PlatformSupportAccessRequests([FromQuery] bool pendingOnly = false, CancellationToken ct = default)
    {
        try { return Ok(await security.GetPlatformSupportAccessRequestsAsync(pendingOnly, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("security/platform-support-access/requests/{id:guid}/review")]
    public async Task<IActionResult> ReviewPlatformSupportAccess(Guid id, ReviewPlatformSupportAccessCommand command, CancellationToken ct)
    {
        try { await security.ReviewPlatformSupportAccessAsync(id, command, ct); return NoContent(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
    }

    [HttpPost("security/platform-support-access/requests/{id:guid}/revoke")]
    public async Task<IActionResult> RevokePlatformSupportAccess(Guid id, RevokePlatformSupportAccessCommand command, CancellationToken ct)
    {
        try { await security.RevokePlatformSupportAccessAsync(id, command, ct); return NoContent(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
    }

    [HttpGet("compliance/controls")]
    public async Task<IActionResult> ComplianceControls(CancellationToken ct)
    {
        try { return Ok(await security.GetComplianceControlsAsync(ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("compliance/reports")]
    public async Task<IActionResult> ComplianceReport(CancellationToken ct)
    {
        try { return Ok(await security.GetComplianceReportAsync(ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("compliance/controls/review")]
    public async Task<IActionResult> ReviewComplianceControl(ReviewComplianceControlCommand command, CancellationToken ct)
    {
        try { await security.ReviewComplianceControlAsync(command, ct); return NoContent(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpGet("compliance/evidence")]
    public async Task<IActionResult> ComplianceEvidence([FromQuery] Guid? controlId, CancellationToken ct)
    {
        try { return Ok(await security.GetComplianceEvidenceAsync(controlId, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("compliance/evidence"), RequestSizeLimit(26_214_400)]
    public async Task<IActionResult> UploadComplianceEvidence([FromForm] UploadEvidenceRequest request, CancellationToken ct)
    {
        if (request.File is null || request.File.Length is <= 0 or > 25 * 1024 * 1024) return BadRequest(new { error = "Evidence file must be between 1 byte and 25 MB." });
        var tenantId = tenant.TenantId;
        if (!tenantId.HasValue || tenant.IsPlatformAdmin) return Forbid();
        var evidenceId = Guid.NewGuid();
        string? storageKey = null;
        try
        {
            await using var input = request.File.OpenReadStream();
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(input, ct));
            input.Position = 0;
            storageKey = await evidenceStorage.SaveAsync(tenantId.Value, evidenceId, input, ct);
            var id = await security.AddComplianceEvidenceAsync(new CreateComplianceEvidenceCommand(evidenceId,
                request.ControlId, Path.GetFileName(request.File.FileName), hash, request.Description, storageKey), ct);
            return Created($"/api/v1/compliance/evidence/{id}", new { id });
        }
        catch (UnauthorizedAccessException) { if (storageKey is not null) await evidenceStorage.DeleteAsync(storageKey, ct); return Forbid(); }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException)
        {
            if (storageKey is not null) await evidenceStorage.DeleteAsync(storageKey, ct);
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("compliance/evidence/{id:guid}")]
    public async Task<IActionResult> DownloadComplianceEvidence(Guid id, CancellationToken ct)
    {
        try
        {
            var file = await security.OpenComplianceEvidenceAsync(id, ct);
            return file is null ? NotFound() : File(file.Content, "application/octet-stream", file.FileName);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("compliance/findings")]
    public async Task<IActionResult> ComplianceFindings([FromQuery] bool openOnly = true, CancellationToken ct = default)
    {
        try { return Ok(await security.GetComplianceFindingsAsync(openOnly, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("compliance/findings")]
    public async Task<IActionResult> CreateComplianceFinding(CreateComplianceFindingCommand command, CancellationToken ct)
    {
        try { var id = await security.CreateComplianceFindingAsync(command, ct); return Created($"/api/v1/compliance/findings/{id}", new { id }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("compliance/remediation")]
    public async Task<IActionResult> SaveComplianceRemediation(UpdateComplianceRemediationCommand command, CancellationToken ct)
    {
        try { await security.SaveComplianceRemediationAsync(command, ct); return NoContent(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpGet("security/backups/status")]
    public async Task<IActionResult> BackupStatus([FromQuery] Guid? tenantId, CancellationToken ct)
    {
        try { return Ok(await security.GetBackupStatusAsync(tenantId, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [Authorize(Policy = DairyPolicies.PlatformAdmin), HttpPost("security/backups/jobs")]
    public async Task<IActionResult> RecordBackupJob(CreateBackupRecordCommand command, CancellationToken ct)
    {
        try { await security.RecordBackupJobAsync(command, ct); return Accepted(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [Authorize(Policy = DairyPolicies.PlatformAdmin), HttpPost("security/backups/verifications")]
    public async Task<IActionResult> RecordBackupVerification(CreateBackupVerificationCommand command, CancellationToken ct)
    {
        try { await security.RecordBackupVerificationAsync(command, ct); return Accepted(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpGet("security/backups/verifications/{backupJobId:guid}")]
    public async Task<IActionResult> BackupVerifications(Guid backupJobId, CancellationToken ct)
    {
        try { return Ok(await security.GetBackupVerificationsAsync(backupJobId, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
    }

    [HttpGet("security/backups/restore-tests")]
    public async Task<IActionResult> RestoreTests([FromQuery] Guid? tenantId, CancellationToken ct)
    {
        try { return Ok(await security.GetRestoreTestsAsync(tenantId, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("security/backups/restore-tests")]
    public async Task<IActionResult> RecordRestoreTest(CreateRestoreTestCommand command, CancellationToken ct)
    {
        try { await security.RecordRestoreTestAsync(command, ct); return Accepted(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpGet("compliance/retention-policies")]
    public async Task<IActionResult> RetentionPolicies(CancellationToken ct)
    {
        try { return Ok(await security.GetRetentionPoliciesAsync(ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPut("compliance/retention-policies")]
    public async Task<IActionResult> SaveRetentionPolicy(SaveRetentionPolicyCommand command, CancellationToken ct)
    {
        try { await security.SaveRetentionPolicyAsync(command, ct); return NoContent(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpGet("compliance/legal-holds")]
    public async Task<IActionResult> LegalHolds(CancellationToken ct)
    {
        try { return Ok(await security.GetLegalHoldsAsync(ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("compliance/legal-holds")]
    public async Task<IActionResult> PlaceLegalHold(PlaceLegalHoldCommand command, CancellationToken ct)
    {
        try { await security.PlaceLegalHoldAsync(command, ct); return Accepted(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("compliance/legal-holds/{id:guid}/release")]
    public async Task<IActionResult> ReleaseLegalHold(Guid id, ReleaseLegalHoldCommand command, CancellationToken ct)
    {
        try { await security.ReleaseLegalHoldAsync(command with { HoldId = id }, ct); return NoContent(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
    }

    [HttpGet("compliance/retention-executions")]
    public async Task<IActionResult> RetentionExecutions(CancellationToken ct)
    {
        try { return Ok(await security.GetRetentionExecutionsAsync(ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    private static string Csv(string? value) => "\"" + (value ?? "").Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}

public sealed record AuditExportRequest(string? ModuleCode, string? Action, DateTimeOffset? FromUtc, DateTimeOffset? ToUtc);
public sealed class UploadEvidenceRequest
{
    public Guid ControlId { get; set; }
    public string? Description { get; set; }
    public IFormFile? File { get; set; }
}
