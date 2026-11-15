using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DairyManagement.Tests;

public sealed class BankPaymentFeatureTests
{
    [Fact]
    public async Task Bank_account_is_encrypted_masked_and_change_history_never_contains_full_account_number()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var farmer = await AddFarmerAsync(fixture, owner.Id);
        using var protection = CreateProtection();
        var cipher = new BankAccountCipher(protection.GetRequiredService<IDataProtectionProvider>());
        var service = NewService(fixture, cipher);

        var created = await service.SaveBeneficiaryAccountAsync(null, AccountRequest(farmer.Id, "001234567890"), TestContext.Current.CancellationToken);
        var stored = await fixture.Db.BeneficiaryBankAccounts.SingleAsync(x => x.Id == created.Id, TestContext.Current.CancellationToken);
        Assert.NotEqual("001234567890", stored.AccountNumberEncrypted);
        Assert.Equal("001234567890", cipher.Unprotect(stored.AccountNumberEncrypted));
        Assert.Equal("••••7890", created.MaskedAccountNumber);

        var updated = await service.SaveBeneficiaryAccountAsync(created.Id,
            AccountRequest(farmer.Id, "009876543210") with { ExpectedRowVersion = created.RowVersion }, TestContext.Current.CancellationToken);
        Assert.Equal("••••3210", updated.MaskedAccountNumber);
        var history = await service.GetBeneficiaryAccountHistoryAsync(created.Id, TestContext.Current.CancellationToken);
        Assert.Contains(history, x => x.Action == "Created");
        Assert.Contains(history, x => x.Action == "Updated");
        Assert.Contains(history, x => x.Action == "AfterUpdate" && x.MaskedSnapshotJson.Contains("3210", StringComparison.Ordinal));
        Assert.All(history, x => Assert.DoesNotContain("009876543210", x.MaskedSnapshotJson, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Invalid_ifsc_is_rejected_before_account_write()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var farmer = await AddFarmerAsync(fixture, owner.Id);
        using var protection = CreateProtection();
        var service = NewService(fixture, new BankAccountCipher(protection.GetRequiredService<IDataProtectionProvider>()));

        var error = await Assert.ThrowsAsync<OperationalOperationException>(() => service.SaveBeneficiaryAccountAsync(null,
            AccountRequest(farmer.Id, "123456789012") with { IFSC = "NOT-AN-IFSC" }, TestContext.Current.CancellationToken));

        Assert.Contains("IFSC format is invalid", error.Message, StringComparison.Ordinal);
        Assert.Empty(await fixture.Db.BeneficiaryBankAccounts.ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Finalized_farmer_payable_is_reserved_and_maker_checker_requires_another_approved_manager()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var farmer = await AddFarmerAsync(fixture, owner.Id);
        fixture.Db.FarmerSettlements.Add(new FarmerSettlement { TenantId = fixture.Tenant.Id, FarmerId = farmer.Id,
            CycleStartDate = new DateOnly(2026, 10, 1), CycleEndDate = new DateOnly(2026, 10, 10),
            Status = FarmerSettlementStatus.Finalized, TotalMilkAmount = 100m, CreatedBy = owner.Id, UpdatedBy = owner.Id,
            FinalizedBy = owner.Id, FinalizedAtUtc = DateTimeOffset.UtcNow });
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var settlement = await fixture.Db.FarmerSettlements.SingleAsync(TestContext.Current.CancellationToken);
        using var protection = CreateProtection();
        var service = NewService(fixture, new BankAccountCipher(protection.GetRequiredService<IDataProtectionProvider>()));
        var account = await service.SaveBeneficiaryAccountAsync(null, AccountRequest(farmer.Id, "123456789012"), TestContext.Current.CancellationToken);

        var eligible = await service.GetEligiblePayablesAsync(BankPaymentSourceType.FarmerSettlement, TestContext.Current.CancellationToken);
        Assert.Single(eligible);
        Assert.Equal(100m, eligible.Single().OutstandingAmount);
        var batch = await service.CreateBatchAsync(new CreateBankPaymentBatchRequest(Guid.NewGuid(), BankPaymentSourceType.FarmerSettlement,
            new DateOnly(2026, 11, 12), [new(settlement.Id, account.Id, 80m)], "Test payment batch"), TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.CreateBatchAsync(new CreateBankPaymentBatchRequest(
            Guid.NewGuid(), BankPaymentSourceType.FarmerSettlement, new DateOnly(2026, 11, 12),
            [new(settlement.Id, account.Id, 30m)], "Must not over reserve"), TestContext.Current.CancellationToken));

        var validated = await service.ValidateBatchAsync(batch.Id, batch.RowVersion, TestContext.Current.CancellationToken);
        Assert.Empty(validated.Errors);
        var pending = await service.RequestApprovalAsync(batch.Id,
            new BankPaymentBatchActionRequest("Ready for owner or manager review", validated.RowVersion), TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ApproveBatchAsync(batch.Id,
            new BankPaymentBatchActionRequest("Maker cannot self approve", pending.RowVersion), TestContext.Current.CancellationToken));

        var manager = await fixture.CreateUserAsync("bank-manager@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        var permissionService = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        await permissionService.GrantAsync(new TenantPermissionGrantRequest(manager.Id, TenantMilkCollectionPermission.BankPaymentsApprove), TestContext.Current.CancellationToken);
        fixture.TenantContext.UserId = manager.Id;
        fixture.TenantContext.IsOwner = false;
        fixture.TenantContext.IsManager = true;
        var approved = await service.ApproveBatchAsync(batch.Id,
            new BankPaymentBatchActionRequest("Reviewed by authorized manager", pending.RowVersion), TestContext.Current.CancellationToken);
        Assert.Equal(BankPaymentBatchStatus.Approved, approved.Status);
        Assert.Equal(BankPaymentReservationStatus.Active, approved.Items.Single().ReservationStatus);
    }

    [Fact]
    public async Task Bank_export_and_submission_do_not_pay_until_separate_user_reconciles_confirmed_response()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var farmer = await AddFarmerAsync(fixture, owner.Id, "=HYPERLINK(\"example\")");
        var settlement = await AddFinalizedSettlementAsync(fixture, farmer.Id, owner.Id, 100m);
        var manager = await fixture.CreateUserAsync("bank-reviewer@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        var permissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        foreach (var permission in new[] { TenantMilkCollectionPermission.BankPaymentsApprove,
                     TenantMilkCollectionPermission.BankPaymentsManageTemplates, TenantMilkCollectionPermission.BankPaymentsImportResponse,
                     TenantMilkCollectionPermission.BankPaymentsReconcile })
            await permissions.GrantAsync(new TenantPermissionGrantRequest(manager.Id, permission), TestContext.Current.CancellationToken);

        using var protection = CreateProtection();
        var cipher = new BankAccountCipher(protection.GetRequiredService<IDataProtectionProvider>());
        var storage = new TestArtifactStorage();
        var service = NewService(fixture, cipher, storage);
        var account = await service.SaveBeneficiaryAccountAsync(null, AccountRequest(farmer.Id, "001234567890"), TestContext.Current.CancellationToken);
        var evidence = Encoding.UTF8.GetBytes("Bank supplied sample for automated test only");
        var hash = Convert.ToHexString(SHA256.HashData(evidence));
        var template = await service.CreateTemplateAsync(new CreateBankExportTemplateRequest("TEST-COPY", "Test Bank (fixture)",
            BankPaymentSourceType.FarmerSettlement, BankExportFileFormat.Csv, "utf-8", "yyyy-MM-dd", "0.00",
            [new("PaymentReference", "Payment Ref", 0), new("BeneficiaryName", "Beneficiary", 1),
                new("AccountNumber", "Account Number", 2), new("IFSC", "IFSC", 3), new("Amount", "Amount", 4),
                new("PaymentDate", "Payment Date", 5)],
            new BankResponseColumnMapping("Payment Ref", "Transaction Ref", "Amount", "Status", "Reason",
                "SUCCESS", "FAILED", "RETURNED", "PENDING", "UNKNOWN", "Payment Date", "yyyy-MM-dd"),
            "Automated test fixture; not a bank certification", hash, "Verify fixture mapping"), TestContext.Current.CancellationToken);

        fixture.TenantContext.UserId = manager.Id;
        fixture.TenantContext.IsOwner = false;
        fixture.TenantContext.IsManager = true;
        await using (var evidenceStream = new MemoryStream(evidence))
            await service.VerifyTemplateAsync(template.VersionId, new VerifyBankExportTemplateRequest("Independent fixture review", hash),
                "sample.csv", evidenceStream, TestContext.Current.CancellationToken);
        fixture.TenantContext.UserId = owner.Id;
        fixture.TenantContext.IsOwner = true;
        fixture.TenantContext.IsManager = false;

        var batch = await service.CreateBatchAsync(new CreateBankPaymentBatchRequest(Guid.NewGuid(), BankPaymentSourceType.FarmerSettlement,
            new DateOnly(2026, 11, 12), [new(settlement.Id, account.Id, 80m)], "Test payment"), TestContext.Current.CancellationToken);
        var validated = await service.ValidateBatchAsync(batch.Id, batch.RowVersion, TestContext.Current.CancellationToken);
        var pending = await service.RequestApprovalAsync(batch.Id,
            new BankPaymentBatchActionRequest("Ready", validated.RowVersion), TestContext.Current.CancellationToken);
        fixture.TenantContext.UserId = manager.Id;
        fixture.TenantContext.IsOwner = false;
        fixture.TenantContext.IsManager = true;
        var approved = await service.ApproveBatchAsync(batch.Id,
            new BankPaymentBatchActionRequest("Reviewed", pending.RowVersion), TestContext.Current.CancellationToken);
        fixture.TenantContext.UserId = owner.Id;
        fixture.TenantContext.IsOwner = true;
        fixture.TenantContext.IsManager = false;
        var artifact = await service.ExportBatchAsync(batch.Id, template.VersionId, approved.RowVersion, TestContext.Current.CancellationToken);
        var exportedFile = await service.DownloadArtifactAsync(artifact.Id, TestContext.Current.CancellationToken);
        var exportText = Encoding.UTF8.GetString(exportedFile!.Content);
        Assert.Contains("\"001234567890\"", exportText, StringComparison.Ordinal);
        Assert.Contains("'=HYPERLINK(", exportText, StringComparison.Ordinal);
        Assert.Empty(await fixture.Db.FarmerPayments.ToListAsync(TestContext.Current.CancellationToken));

        var submitted = await service.RecordSubmissionAsync(batch.Id,
            new RecordBankSubmissionRequest("PORTAL-REF-001", "Uploaded manually",
                (await service.GetBatchAsync(batch.Id, TestContext.Current.CancellationToken))!.RowVersion), TestContext.Current.CancellationToken);
        Assert.Equal(BankPaymentBatchStatus.SubmittedToBank, submitted.Status);
        Assert.Empty(await fixture.Db.FarmerPayments.ToListAsync(TestContext.Current.CancellationToken));

        fixture.TenantContext.UserId = manager.Id;
        fixture.TenantContext.IsOwner = false;
        fixture.TenantContext.IsManager = true;
        var response = Encoding.UTF8.GetBytes($"Payment Ref,Transaction Ref,Amount,Status,Reason,Payment Date\n{submitted.Items.Single().PaymentReference},BANK-TXN-001,80.00,SUCCESS,,2026-11-12\n");
        await using var responseStream = new MemoryStream(response);
        var imported = await service.ImportResponseAsync(batch.Id, template.VersionId, "bank-response.csv", responseStream, TestContext.Current.CancellationToken);
        Assert.Empty(await fixture.Db.FarmerPayments.ToListAsync(TestContext.Current.CancellationToken));

        fixture.TenantContext.UserId = owner.Id;
        fixture.TenantContext.IsOwner = true;
        fixture.TenantContext.IsManager = false;
        var reconciled = await service.ReconcileResponseAsync(imported.Id,
            new ReviewBankResponseImportRequest("Inspected the original bank response artifact", imported.RowVersion), TestContext.Current.CancellationToken);
        Assert.Equal(BankResponseImportStatus.Reconciled, reconciled.Status);
        Assert.Single(await fixture.Db.FarmerPayments.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, await fixture.Db.BankPaymentReconciliations.CountAsync(x => x.BatchItemId == submitted.Items.Single().Id,
            TestContext.Current.CancellationToken));
        await service.ReconcileResponseAsync(imported.Id,
            new ReviewBankResponseImportRequest("Idempotent repeat", reconciled.RowVersion), TestContext.Current.CancellationToken);
        Assert.Single(await fixture.Db.FarmerPayments.ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Retry_requires_confirmed_failure_and_late_success_cancels_only_unsent_retry()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var farmer = await AddFarmerAsync(fixture, owner.Id);
        var settlement = await AddFinalizedSettlementAsync(fixture, farmer.Id, owner.Id, 100m);
        var manager = await fixture.CreateUserAsync("late-bank-reviewer@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        var permissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        foreach (var permission in new[] { TenantMilkCollectionPermission.BankPaymentsApprove,
                     TenantMilkCollectionPermission.BankPaymentsManageTemplates, TenantMilkCollectionPermission.BankPaymentsImportResponse,
                     TenantMilkCollectionPermission.BankPaymentsReconcile })
            await permissions.GrantAsync(new TenantPermissionGrantRequest(manager.Id, permission), TestContext.Current.CancellationToken);
        using var protection = CreateProtection();
        var storage = new TestArtifactStorage();
        var service = NewService(fixture, new BankAccountCipher(protection.GetRequiredService<IDataProtectionProvider>()), storage);
        var account = await service.SaveBeneficiaryAccountAsync(null, AccountRequest(farmer.Id, "123456789012"), TestContext.Current.CancellationToken);
        var evidence = Encoding.UTF8.GetBytes("Independent test-only specification sample");
        var hash = Convert.ToHexString(SHA256.HashData(evidence));
        var template = await service.CreateTemplateAsync(TestTemplateRequest("TEST-LATE", hash), TestContext.Current.CancellationToken);
        fixture.TenantContext.UserId = manager.Id; fixture.TenantContext.IsOwner = false; fixture.TenantContext.IsManager = true;
        await using (var evidenceStream = new MemoryStream(evidence))
            await service.VerifyTemplateAsync(template.VersionId, new("Second reviewer checked test fixture", hash), "test-spec.csv", evidenceStream, TestContext.Current.CancellationToken);
        fixture.TenantContext.UserId = owner.Id; fixture.TenantContext.IsOwner = true; fixture.TenantContext.IsManager = false;

        var batch = await service.CreateBatchAsync(new CreateBankPaymentBatchRequest(Guid.NewGuid(), BankPaymentSourceType.FarmerSettlement,
            new DateOnly(2026, 11, 12), [new(settlement.Id, account.Id, 80m)], "Retry test"), TestContext.Current.CancellationToken);
        var validation = await service.ValidateBatchAsync(batch.Id, batch.RowVersion, TestContext.Current.CancellationToken);
        var approval = await service.RequestApprovalAsync(batch.Id, new("Submit for approval", validation.RowVersion), TestContext.Current.CancellationToken);
        fixture.TenantContext.UserId = manager.Id; fixture.TenantContext.IsOwner = false; fixture.TenantContext.IsManager = true;
        var approved = await service.ApproveBatchAsync(batch.Id, new("Approved by manager", approval.RowVersion), TestContext.Current.CancellationToken);
        fixture.TenantContext.UserId = owner.Id; fixture.TenantContext.IsOwner = true; fixture.TenantContext.IsManager = false;
        var artifact = await service.ExportBatchAsync(batch.Id, template.VersionId, approved.RowVersion, TestContext.Current.CancellationToken);
        var exportedBatch = await service.GetBatchAsync(batch.Id, TestContext.Current.CancellationToken);
        var submitted = await service.RecordSubmissionAsync(batch.Id, new("PORTAL-FAIL-001", null, exportedBatch!.RowVersion), TestContext.Current.CancellationToken);

        fixture.TenantContext.UserId = manager.Id; fixture.TenantContext.IsOwner = false; fixture.TenantContext.IsManager = true;
        var failureFile = Encoding.UTF8.GetBytes($"Payment Ref,Transaction Ref,Amount,Status,Reason,Payment Date\n{submitted.Items.Single().PaymentReference},BANK-TXN-FAIL,80.00,FAILED,Account rejected,2026-11-12\n");
        await using var failureStream = new MemoryStream(failureFile);
        var failureImport = await service.ImportResponseAsync(batch.Id, template.VersionId, "failure.csv", failureStream, TestContext.Current.CancellationToken);
        fixture.TenantContext.UserId = owner.Id; fixture.TenantContext.IsOwner = true; fixture.TenantContext.IsManager = false;
        await service.ReconcileResponseAsync(failureImport.Id, new("Confirmed failure in original response", failureImport.RowVersion), TestContext.Current.CancellationToken);

        var failedItem = (await service.GetBatchAsync(batch.Id, TestContext.Current.CancellationToken))!.Items.Single();
        Assert.Equal(BankPaymentItemStatus.Failed, failedItem.Status);
        Assert.Equal(BankPaymentReservationStatus.Released, failedItem.ReservationStatus);
        var retry = await service.RetryFailedItemAsync(new(failedItem.Id, account.Id, "Correct the bank details and retry", Guid.NewGuid()), TestContext.Current.CancellationToken);
        Assert.NotEqual(failedItem.PaymentReference, retry.Items.Single().PaymentReference);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.RetryFailedItemAsync(
            new(failedItem.Id, account.Id, "Do not allow parallel retry", Guid.NewGuid()), TestContext.Current.CancellationToken));

        fixture.TenantContext.UserId = manager.Id; fixture.TenantContext.IsOwner = false; fixture.TenantContext.IsManager = true;
        var lateFile = Encoding.UTF8.GetBytes($"Payment Ref,Transaction Ref,Amount,Status,Reason,Payment Date\n{failedItem.PaymentReference},BANK-TXN-LATE,80.00,SUCCESS,,2026-11-12\n");
        await using var lateStream = new MemoryStream(lateFile);
        var lateImport = await service.ImportResponseAsync(batch.Id, template.VersionId, "late-success.csv", lateStream, TestContext.Current.CancellationToken);
        fixture.TenantContext.UserId = owner.Id; fixture.TenantContext.IsOwner = true; fixture.TenantContext.IsManager = false;
        var exceptionImport = await service.ReconcileResponseAsync(lateImport.Id,
            new("Late success conflicts with earlier failure", lateImport.RowVersion), TestContext.Current.CancellationToken);
        Assert.Contains(exceptionImport.Rows, x => x.MatchStatus == BankResponseRowStatus.Ambiguous);

        var lateApproved = await service.ConfirmLateSuccessAsync(exceptionImport.Id, exceptionImport.Rows.Single().Id,
            new("Reviewed original bank file; unsent retry draft is cancelled", exceptionImport.RowVersion), TestContext.Current.CancellationToken);
        var retryAfterLate = await service.GetBatchAsync(retry.Id, TestContext.Current.CancellationToken);
        Assert.Equal(BankPaymentBatchStatus.Cancelled, retryAfterLate!.Status);
        Assert.Equal(BankPaymentReservationStatus.Released, retryAfterLate.Items.Single().ReservationStatus);
        Assert.Equal(BankPaymentItemStatus.Succeeded, (await service.GetBatchAsync(batch.Id, TestContext.Current.CancellationToken))!.Items.Single().Status);
        Assert.Single(await fixture.Db.BankPaymentLateConfirmations.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Single(await fixture.Db.FarmerPayments.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(BankResponseImportStatus.Reconciled, lateApproved.Status);
    }

    private static ServiceProvider CreateProtection()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        return services.BuildServiceProvider();
    }

    private static BankPaymentManagementService NewService(IdentityFixture fixture, BankAccountCipher cipher, TestArtifactStorage? storage = null)
    {
        var permissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        return new BankPaymentManagementService(fixture.Db, fixture.TenantContext, permissions, cipher, storage ?? new TestArtifactStorage());
    }

    private static UpsertBeneficiaryBankAccountRequest AccountRequest(Guid farmerId, string number)
        => new(BankBeneficiaryType.Farmer, farmerId, "Test Farmer", "HDFC Bank", number,
            "HDFC0001234", BankAccountType.Savings, true, true, "Farmer provided bank passbook");

    private static CreateBankExportTemplateRequest TestTemplateRequest(string code, string sha256)
        => new(code, "Test fixture bank", BankPaymentSourceType.FarmerSettlement, BankExportFileFormat.Csv,
            "utf-8", "yyyy-MM-dd", "0.00",
            [new("PaymentReference", "Payment Ref", 0), new("BeneficiaryName", "Beneficiary", 1),
                new("AccountNumber", "Account Number", 2), new("IFSC", "IFSC", 3), new("Amount", "Amount", 4),
                new("PaymentDate", "Payment Date", 5)],
            new BankResponseColumnMapping("Payment Ref", "Transaction Ref", "Amount", "Status", "Reason",
                "SUCCESS", "FAILED", "RETURNED", "PENDING", "UNKNOWN", "Payment Date", "yyyy-MM-dd"),
            "Test fixture only; no bank compatibility claim", sha256, "Automated test template");

    private static async Task<Farmer> AddFarmerAsync(IdentityFixture fixture, string actor, string name = "Bank Test Farmer")
    {
        var farmer = new Farmer { TenantId = fixture.Tenant.Id, FarmerCode = "BANK-001", FullName = name,
            MobileNumber = "9111111111", Village = "Rampur", District = "Karnal", State = "Haryana", Pincode = "132001",
            RegistrationDate = new DateOnly(2026, 1, 1), CreatedBy = actor };
        fixture.Db.Farmers.Add(farmer);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return farmer;
    }

    private static async Task<FarmerSettlement> AddFinalizedSettlementAsync(IdentityFixture fixture, Guid farmerId, string actor, decimal amount)
    {
        var settlement = new FarmerSettlement { TenantId = fixture.Tenant.Id, FarmerId = farmerId,
            CycleStartDate = new DateOnly(2026, 11, 1), CycleEndDate = new DateOnly(2026, 11, 10),
            Status = FarmerSettlementStatus.Finalized, TotalMilkAmount = amount, CreatedBy = actor, UpdatedBy = actor,
            FinalizedBy = actor, FinalizedAtUtc = DateTimeOffset.UtcNow };
        fixture.Db.FarmerSettlements.Add(settlement);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return settlement;
    }

    private sealed class TestArtifactStorage : IBankPaymentArtifactStorage
    {
        private readonly Dictionary<string, byte[]> _files = new(StringComparer.Ordinal);
        public Task<string> StoreAsync(Guid tenantId, Guid artifactId, byte[] content, CancellationToken cancellationToken)
        { var key = $"{tenantId:N}/{artifactId:N}"; _files[key] = content.ToArray(); return Task.FromResult(key); }
        public Task<byte[]?> ReadAsync(string storageKey, CancellationToken cancellationToken)
            => Task.FromResult(_files.TryGetValue(storageKey, out var value) ? value.ToArray() : null);
        public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
        { _files.Remove(storageKey); return Task.CompletedTask; }
    }
}
