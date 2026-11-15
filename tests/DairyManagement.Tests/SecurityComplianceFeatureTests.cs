using DairyManagement.Core.Entities;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Security;
using DairyManagement.Core.Security;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DairyManagement.Tests;

public sealed class SecurityComplianceFeatureTests
{
    [Fact]
    public async Task Audit_events_are_hashed_on_insert_and_immutable_in_the_context()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var auditEvent = new AuditEvent
        {
            TenantId = fixture.Tenant.Id,
            ActorUserId = fixture.TenantContext.UserId,
            ActorType = "User",
            ModuleCode = "Tests",
            EntityType = "SecurityComplianceFeatureTests",
            EntityId = Guid.NewGuid().ToString("N"),
            Action = "AuditChainTest",
            Outcome = "Succeeded"
        };

        fixture.Db.AuditEvents.Add(auditEvent);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var integrity = Assert.Single(fixture.Db.AuditIntegrityRecords.Where(x => x.AuditEventId == auditEvent.Id));
        Assert.Equal(auditEvent.TenantId, integrity.TenantId);
        Assert.Equal(64, integrity.EventHash.Length);
        Assert.Equal("sha256-chain-v1", integrity.KeyId);

        auditEvent.Action = "ChangedAfterInsert";
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Module19_append_only_tables_disable_sql_server_output_clause()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=Module19ModelOnly;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        await using var db = new ApplicationDbContext(options);
        var model = db.Model;
        var immutableTypes = new[]
        {
            typeof(PermissionChangeHistory), typeof(RoleAssignmentHistory), typeof(AuditEvent),
            typeof(AuditEventDetail), typeof(AuditIntegrityRecord), typeof(ApprovalDecision),
            typeof(ApprovalHistory), typeof(SecurityEvent), typeof(SecurityAlertReview),
            typeof(ComplianceEvidence), typeof(ComplianceReview), typeof(BackupJobRecord),
            typeof(BackupVerification), typeof(RestoreTestRecord), typeof(RetentionExecutionHistory)
        };

        foreach (var entityType in immutableTypes)
        {
            var metadata = model.FindEntityType(entityType);
            Assert.NotNull(metadata);
            Assert.Equal(false, metadata.FindAnnotation("SqlServer:UseSqlOutputClause")?.Value);
        }
    }

    [Fact]
    public async Task Explicit_role_deny_overrides_a_preserved_legacy_user_grant()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var security = new SecurityComplianceService(fixture.Db, fixture.TenantContext, fixture.Users,
            fixture.Roles, new NoopComplianceEvidenceStorage());
        await security.GetPermissionCatalogAsync(TestContext.Current.CancellationToken);
        var ownerId = fixture.TenantContext.UserId!;
        var manager = await fixture.CreateUserAsync("manager-permissions@example.test", "Manager", fixture.Tenant.Id);
        fixture.Db.TenantRolePermissions.Add(new TenantRolePermission
        {
            TenantId = fixture.Tenant.Id, RoleName = "Manager", PermissionCode = "MilkCollection.Correct",
            IsGranted = false, UpdatedByUserId = fixture.TenantContext.UserId!, RowVersion = [1, 2, 3, 4, 5, 6, 7, 8]
        });
        fixture.Db.TenantUserPermissionGrants.Add(new TenantUserPermissionGrant
        {
            TenantId = fixture.Tenant.Id, UserId = manager.Id, Permission = TenantMilkCollectionPermission.CorrectCollections,
            GrantedAtUtc = DateTimeOffset.UtcNow, GrantedBy = fixture.TenantContext.UserId!
        });
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);

        fixture.TenantContext.UserId = manager.Id;
        fixture.TenantContext.IsOwner = false;
        Assert.False(await security.HasPermissionAsync("MilkCollection.Correct", "Tenant", null,
            TestContext.Current.CancellationToken));
        fixture.TenantContext.UserId = ownerId;
        fixture.TenantContext.IsOwner = true;
        var effective = await security.GetUserPermissionsAsync(manager.Id, TestContext.Current.CancellationToken);
        Assert.Contains(effective, x => x.PermissionCode == "MilkCollection.Correct" && x.Source == "Role" && x.Effect == "Deny");
    }

    [Fact]
    public async Task Repeated_sensitive_exports_create_one_deduplicated_security_alert()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var security = new SecurityComplianceService(fixture.Db, fixture.TenantContext, fixture.Users,
            fixture.Roles, new NoopComplianceEvidenceStorage());
        await security.SaveSecurityPolicyAsync(new SaveSecurityPolicyCommand("SEC_SENSITIVE_EXPORT", true,
            SecuritySeverity.High, 2, 60, 30, "Set export alert sensitivity"), TestContext.Current.CancellationToken);
        for (var i = 0; i < 2; i++)
            await security.RecordSecurityEventAsync(new RecordSecurityEventCommand(fixture.Tenant.Id,
                fixture.TenantContext.UserId, "Export.Completed", "Succeeded", SecuritySeverity.Informational,
                fixture.TenantContext.UserId), TestContext.Current.CancellationToken);

        var alert = Assert.Single(fixture.Db.SecurityAlerts.Where(x => x.TenantId == fixture.Tenant.Id
            && x.RuleCode == "SEC_SENSITIVE_EXPORT"));
        Assert.Equal(2, alert.EventCount);
        Assert.Equal(SecuritySeverity.High, alert.Severity);
        Assert.Equal(SecurityAlertState.Open, alert.State);
    }

    [Fact]
    public async Task Approval_requester_can_cancel_pending_request_with_audited_reason()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var requester = await fixture.CreateUserAsync("requester-approval@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        fixture.TenantContext.UserId = requester.Id;
        fixture.TenantContext.IsOwner = false;
        var request = new ApprovalRequest
        {
            TenantId = fixture.Tenant.Id, PolicyVersionId = Guid.NewGuid(), ModuleCode = "Inventory",
            ActionCode = "WriteOff", SourceEntityType = "InventoryAdjustment", SourceEntityId = Guid.NewGuid().ToString("N"),
            RequestedByUserId = requester.Id, IdempotencyKey = Guid.NewGuid().ToString("N"),
            Reason = "Damaged goods review", ExpiresAtUtc = DateTimeOffset.UtcNow.AddDays(1), RowVersion = [1, 2, 3, 4, 5, 6, 7, 8]
        };
        fixture.Db.ApprovalRequests.Add(request);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var security = new SecurityComplianceService(fixture.Db, fixture.TenantContext, fixture.Users,
            fixture.Roles, new NoopComplianceEvidenceStorage());
        await security.CancelApprovalAsync(request.Id, new CancelApprovalCommand("Request submitted in error"),
            TestContext.Current.CancellationToken);

        Assert.Equal(ApprovalRequestState.Cancelled, request.State);
        var history = Assert.Single(fixture.Db.ApprovalHistories.Where(x => x.ApprovalRequestId == request.Id));
        Assert.Equal("Cancelled", history.Action);
        Assert.Equal("Request submitted in error", history.Reason);
        Assert.Contains(fixture.Db.AuditEvents, x => x.EntityType == "InventoryAdjustment" && x.Action == "ApprovalCancelled");
    }

    [Fact]
    public async Task Repeated_invalid_webhooks_are_hashed_and_create_a_platform_alert()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var security = new SecurityComplianceService(fixture.Db, fixture.TenantContext, fixture.Users,
            fixture.Roles, new NoopComplianceEvidenceStorage());
        const string sourceAddress = "192.0.2.25";
        for (var i = 0; i < 5; i++)
            await security.RecordSecurityEventAsync(new RecordSecurityEventCommand(null, null,
                "Webhook.VerificationFailed", "Failed", SecuritySeverity.High, sourceAddress),
                TestContext.Current.CancellationToken);

        var events = fixture.Db.SecurityEvents.Where(x => x.EventCode == "Webhook.VerificationFailed").ToList();
        Assert.Equal(5, events.Count);
        var securityEvent = events[0];
        Assert.NotEqual(sourceAddress, securityEvent.SubjectHash);
        Assert.Equal(64, securityEvent.SubjectHash!.Length);
        var alert = Assert.Single(fixture.Db.SecurityAlerts.Where(x => x.TenantId == null
            && x.RuleCode == "WEBHOOK_SIGNATURE_FAILURE"));
        Assert.Equal(5, alert.EventCount);
    }

    [Fact]
    public async Task Compliance_report_counts_only_the_current_tenants_findings_and_controls()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var security = new SecurityComplianceService(fixture.Db, fixture.TenantContext, fixture.Users,
            fixture.Roles, new NoopComplianceEvidenceStorage());
        var controls = await security.GetComplianceControlsAsync(TestContext.Current.CancellationToken);
        var control = Assert.Single(controls, x => x.Code == "ACCESS-01");
        await security.CreateComplianceFindingAsync(new CreateComplianceFindingCommand(control.Id,
            "Access review follow-up", "Review the assigned role list and record the result.", "High"),
            TestContext.Current.CancellationToken);

        var report = await security.GetComplianceReportAsync(TestContext.Current.CancellationToken);

        Assert.Equal(10, report.ControlsTotal);
        Assert.Equal(1, report.ControlsWithFindings);
        Assert.Equal(1, report.OpenFindingCount);
        Assert.Equal(1, report.HighOrCriticalFindingCount);
    }

    private sealed class NoopComplianceEvidenceStorage : IComplianceEvidenceStorage
    {
        public Task<string> SaveAsync(Guid tenantId, Guid evidenceId, Stream content, CancellationToken cancellationToken)
            => Task.FromResult($"{tenantId:N}/{evidenceId:N}");
        public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
            => Task.FromResult<Stream?>(null);
        public Task DeleteAsync(string storageKey, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
