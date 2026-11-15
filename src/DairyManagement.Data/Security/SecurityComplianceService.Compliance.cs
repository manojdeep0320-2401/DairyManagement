using System.Text.Json;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Security;

public sealed partial class SecurityComplianceService
{
    private static readonly (string Code, string Domain, string Title, string Description)[] ControlCatalog =
    [
        ("ACCESS-01", "Access management", "Review active users and roles", "Confirm active accounts and assigned roles are appropriate."),
        ("ACCESS-02", "Access management", "Review privileged permissions", "Review approvals and overrides for privileged tenant permissions."),
        ("QUALITY-01", "Milk quality", "Review milk quality records", "Review quality testing, decisions and retest approvals."),
        ("FOOD-01", "Food safety", "Review food safety procedures", "Maintain the dairy's applicable food safety procedures and evidence."),
        ("VET-01", "Veterinary records", "Review livestock treatment history", "Review treatment and withdrawal history and supporting evidence."),
        ("FIN-01", "Financial records", "Review financial record controls", "Review retention and change controls for financial records."),
        ("TAX-01", "Tax records", "Review tax invoice records", "Review invoice record handling against requirements confirmed by qualified advisors."),
        ("PRIVACY-01", "Privacy", "Review personal data handling", "Review access, minimization, exports and retention for personal information."),
        ("BACKUP-01", "Backup and recovery", "Review backup and recovery evidence", "Review backup monitoring and successful restore test evidence."),
        ("AUDIT-01", "Audit", "Review audit monitoring", "Review audit access, integrity records and unresolved audit findings.")
    ];

    private async Task EnsureComplianceCatalogAsync(CancellationToken ct)
    {
        var codes = ControlCatalog.Select(x => x.Code).ToArray();
        var existing = await _db.ComplianceControls.Select(x => x.Code).ToListAsync(ct);
        var known = existing.ToHashSet(StringComparer.Ordinal);
        var missing = ControlCatalog.Where(x => !known.Contains(x.Code)).ToArray();
        if (missing.Length == 0) return;
        _db.ComplianceControls.AddRange(missing.Select(x => new ComplianceControl
        { Code = x.Code, Domain = x.Domain, Title = x.Title, Description = x.Description, AssessmentType = "SelfAssessment" }));
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            _db.ChangeTracker.Clear();
            var seeded = await _db.ComplianceControls.Select(x => x.Code).ToListAsync(ct);
            if (codes.Any(x => !seeded.Contains(x, StringComparer.Ordinal))) throw;
        }
    }

    public async Task<IReadOnlyList<ComplianceControlView>> GetComplianceControlsAsync(CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        if (!_tenant.IsOwner) await RequirePermissionAsync("Compliance.View", ct);
        await EnsureComplianceCatalogAsync(ct);
        var controls = await _db.ComplianceControls.AsNoTracking().Where(x => x.IsEnabled)
            .OrderBy(x => x.Domain).ThenBy(x => x.Code).ToListAsync(ct);
        foreach (var control in controls)
        {
            if (!await _db.TenantComplianceControls.AnyAsync(x => x.TenantId == tenantId && x.ControlId == control.Id, ct))
                _db.TenantComplianceControls.Add(new TenantComplianceControl { TenantId = tenantId, ControlId = control.Id, RowVersion = NewVersion() });
        }
        await _db.SaveChangesAsync(ct);
        return await (from control in _db.ComplianceControls.AsNoTracking()
                      join tenantControl in _db.TenantComplianceControls.AsNoTracking()
                        on control.Id equals tenantControl.ControlId
                      where tenantControl.TenantId == tenantId && control.IsEnabled
                      orderby control.Domain, control.Code
                      select new ComplianceControlView(control.Id, control.Code, control.Domain, control.Title,
                          control.Description, control.AssessmentType, tenantControl.State, tenantControl.OwnerUserId,
                          tenantControl.ReviewDueDate)).ToListAsync(ct);
    }

    public async Task<ComplianceReportView> GetComplianceReportAsync(CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        if (!_tenant.IsOwner) await RequirePermissionAsync("Compliance.View", ct);
        var controls = await GetComplianceControlsAsync(ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var evidenceCount = await _db.ComplianceEvidence.CountAsync(x => x.TenantId == tenantId, ct);
        var findings = await _db.ComplianceFindings.AsNoTracking().Where(x => x.TenantId == tenantId)
            .Select(x => new { x.State, x.Severity }).ToListAsync(ct);
        return new ComplianceReportView(DateTimeOffset.UtcNow, controls.Count,
            controls.Count(x => x.State == ComplianceState.NotStarted),
            controls.Count(x => x.State == ComplianceState.InProgress),
            controls.Count(x => x.State == ComplianceState.ReadyForReview),
            controls.Count(x => x.State == ComplianceState.Accepted),
            controls.Count(x => x.State == ComplianceState.Finding),
            controls.Count(x => x.ReviewDueDate.HasValue && x.ReviewDueDate.Value < today
                && x.State is not (ComplianceState.Accepted or ComplianceState.Closed)),
            evidenceCount, findings.Count(x => x.State != "Closed"),
            findings.Count(x => x.State != "Closed" && (x.Severity is "High" or "Critical")));
    }

    public async Task ReviewComplianceControlAsync(ReviewComplianceControlCommand command, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var actor = await RequireActiveOwnerAsync(tenantId, ct);
        var row = await _db.TenantComplianceControls.SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.ControlId == command.ControlId, ct) ?? throw new KeyNotFoundException("Compliance control was not found.");
        if (command.State == ComplianceState.Accepted
            && !await _db.ComplianceEvidence.AnyAsync(x => x.TenantId == tenantId && x.ControlId == command.ControlId, ct))
            throw new InvalidOperationException("Attach at least one evidence record before accepting this control.");
        row.State = command.State;
        row.UpdatedAtUtc = DateTimeOffset.UtcNow;
        row.RowVersion = NewVersion();
        _db.ComplianceReviews.Add(new ComplianceReview
        {
            TenantId = tenantId, ControlId = command.ControlId,
            State = command.State is ComplianceState.Accepted or ComplianceState.ReadyForReview
                ? EvidenceReviewState.Accepted : EvidenceReviewState.Pending,
            ReviewerUserId = actor.Id, Reason = command.Reason.Trim()
        });
        AddAudit(tenantId, actor.Id, "Compliance", "ComplianceControl", command.ControlId.ToString("N"), "Reviewed",
            JsonSerializer.Serialize(new { command.State }));
        await _db.SaveChangesAsync(ct);
    }

    public async Task<Guid> AddComplianceEvidenceAsync(CreateComplianceEvidenceCommand command, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var actor = await RequireActiveOwnerAsync(tenantId, ct);
        if (!IsSha256(command.Sha256)) throw new InvalidOperationException("Evidence requires a valid SHA-256 digest.");
        if (command.EvidenceId == Guid.Empty) throw new InvalidOperationException("Evidence ID is required.");
        var controlExists = await _db.ComplianceControls.AnyAsync(x => x.Id == command.ControlId && x.IsEnabled, ct);
        if (!controlExists) throw new KeyNotFoundException("Compliance control was not found.");
        var expectedStorageKey = $"{tenantId:N}/{command.EvidenceId:N}";
        if (!string.Equals(command.StorageKey, expectedStorageKey, StringComparison.Ordinal))
            throw new UnauthorizedAccessException("Evidence storage must use its server-created tenant key.");
        var evidence = new ComplianceEvidence
        {
            Id = command.EvidenceId, TenantId = tenantId, ControlId = command.ControlId, FileName = Path.GetFileName(command.FileName.Trim()),
            Sha256 = command.Sha256.ToUpperInvariant(), Description = command.Description?.Trim(),
            StorageKey = command.StorageKey, UploadedByUserId = actor.Id
        };
        if (string.IsNullOrWhiteSpace(evidence.FileName)) throw new InvalidOperationException("Evidence file name is required.");
        var tenantControl = await _db.TenantComplianceControls.SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.ControlId == command.ControlId, ct);
        if (tenantControl is null)
            _db.TenantComplianceControls.Add(new TenantComplianceControl { TenantId = tenantId, ControlId = command.ControlId, RowVersion = NewVersion() });
        else if (tenantControl.State == ComplianceState.NotStarted)
        {
            tenantControl.State = ComplianceState.InProgress;
            tenantControl.RowVersion = NewVersion();
            tenantControl.UpdatedAtUtc = DateTimeOffset.UtcNow;
        }
        _db.ComplianceEvidence.Add(evidence);
        AddAudit(tenantId, actor.Id, "Compliance", "ComplianceEvidence", evidence.Id.ToString("N"), "Uploaded",
            JsonSerializer.Serialize(new { evidence.ControlId, evidence.Sha256 }));
        await _db.SaveChangesAsync(ct);
        return evidence.Id;
    }

    public async Task<ComplianceEvidenceDownload?> OpenComplianceEvidenceAsync(Guid evidenceId, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        if (!_tenant.IsOwner) await RequirePermissionAsync("Compliance.View", ct);
        var evidence = await _db.ComplianceEvidence.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.Id == evidenceId, ct);
        if (evidence is null || string.IsNullOrWhiteSpace(evidence.StorageKey)) return null;
        var content = await _evidenceStorage.OpenReadAsync(evidence.StorageKey, ct);
        if (content is null) return null;
        AddAudit(tenantId, RequireActorId(), "Compliance", "ComplianceEvidence", evidence.Id.ToString("N"), "ContentAccessed",
            JsonSerializer.Serialize(new { evidence.ControlId, evidence.Sha256 }));
        await _db.SaveChangesAsync(ct);
        return new ComplianceEvidenceDownload(content, evidence.FileName, evidence.Sha256);
    }

    public async Task<IReadOnlyList<ComplianceEvidenceView>> GetComplianceEvidenceAsync(Guid? controlId, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        if (!_tenant.IsOwner) await RequirePermissionAsync("Compliance.View", ct);
        var query = _db.ComplianceEvidence.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (controlId.HasValue) query = query.Where(x => x.ControlId == controlId.Value);
        var result = await query.OrderByDescending(x => x.UploadedAtUtc).Take(500)
            .Select(x => new ComplianceEvidenceView(x.Id, x.ControlId, x.FileName, x.Sha256, x.Description,
                x.UploadedByUserId, x.UploadedAtUtc, x.RetainUntilUtc)).ToListAsync(ct);
        AddAudit(tenantId, RequireActorId(), "Compliance", "ComplianceEvidence", controlId?.ToString("N"), "ListViewed");
        await _db.SaveChangesAsync(ct);
        return result;
    }

    public async Task<Guid> CreateComplianceFindingAsync(CreateComplianceFindingCommand command, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var actor = await RequireActiveOwnerAsync(tenantId, ct);
        if (!await _db.ComplianceControls.AnyAsync(x => x.Id == command.ControlId, ct))
            throw new KeyNotFoundException("Compliance control was not found.");
        var finding = new ComplianceFinding
        {
            TenantId = tenantId, ControlId = command.ControlId, Title = command.Title.Trim(),
            Description = command.Description.Trim(), Severity = command.Severity, CreatedByUserId = actor.Id,
            RowVersion = NewVersion()
        };
        _db.ComplianceFindings.Add(finding);
        var control = await _db.TenantComplianceControls.SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.ControlId == command.ControlId, ct);
        if (control is not null) { control.State = ComplianceState.Finding; control.RowVersion = NewVersion(); control.UpdatedAtUtc = DateTimeOffset.UtcNow; }
        AddAudit(tenantId, actor.Id, "Compliance", "ComplianceFinding", finding.Id.ToString("N"), "Created",
            JsonSerializer.Serialize(new { finding.ControlId, finding.Severity }));
        await _db.SaveChangesAsync(ct);
        return finding.Id;
    }

    public async Task<IReadOnlyList<ComplianceFindingView>> GetComplianceFindingsAsync(bool openOnly, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        if (!_tenant.IsOwner) await RequirePermissionAsync("Compliance.View", ct);
        var query = _db.ComplianceFindings.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (openOnly) query = query.Where(x => x.State != "Closed");
        return await query.OrderByDescending(x => x.CreatedAtUtc).Take(500)
            .Select(x => new ComplianceFindingView(x.Id, x.ControlId, x.Title, x.Description, x.Severity,
                x.State, x.CreatedByUserId, x.CreatedAtUtc)).ToListAsync(ct);
    }

    public async Task SaveComplianceRemediationAsync(UpdateComplianceRemediationCommand command, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var actor = await RequireActiveOwnerAsync(tenantId, ct);
        var finding = await _db.ComplianceFindings.SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.Id == command.FindingId, ct) ?? throw new KeyNotFoundException("Compliance finding was not found.");
        if (command.State is not ("Open" or "InProgress" or "Completed")) throw new InvalidOperationException("Choose a valid remediation state.");
        var remediation = await _db.ComplianceRemediations.SingleOrDefaultAsync(x => x.TenantId == tenantId
            && x.FindingId == finding.Id, ct);
        if (remediation is null)
            _db.ComplianceRemediations.Add(new ComplianceRemediation
            {
                TenantId = tenantId, FindingId = finding.Id, ActionDescription = command.ActionDescription.Trim(),
                AssignedToUserId = command.AssignedToUserId, DueDate = command.DueDate, State = command.State,
                UpdatedByUserId = actor.Id
            });
        else
        {
            remediation.ActionDescription = command.ActionDescription.Trim();
            remediation.AssignedToUserId = command.AssignedToUserId;
            remediation.DueDate = command.DueDate;
            remediation.State = command.State;
            remediation.UpdatedByUserId = actor.Id;
            remediation.UpdatedAtUtc = DateTimeOffset.UtcNow;
        }
        if (command.State == "Completed") finding.State = "Closed";
        finding.RowVersion = NewVersion();
        AddAudit(tenantId, actor.Id, "Compliance", "ComplianceFinding", finding.Id.ToString("N"), "RemediationUpdated",
            JsonSerializer.Serialize(new { command.State, command.DueDate }));
        await _db.SaveChangesAsync(ct);
    }

    private static bool IsSha256(string value)
    {
        if (value.Length != 64) return false;
        return value.All(Uri.IsHexDigit);
    }
}
