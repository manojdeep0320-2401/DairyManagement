using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DairyManagement.Tests;

public sealed class FarmerAdvanceFeatureTests
{
    [Fact]
    public async Task Approval_disbursement_repayment_and_fifo_preview_use_posted_principal_only()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var farmer = await AddFarmerAsync(fixture, owner.Id, "ADV-001", "9111111001");
        var permissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        var service = new FarmerAdvanceService(fixture.Db, fixture.TenantContext, permissions);

        var draft = await service.CreateAsync(farmer.Id,
            new CreateFarmerAdvanceRequest("GENERAL", "General", 50m, "Emergency animal feed", new DateOnly(2026, 10, 2), null),
            TestContext.Current.CancellationToken);
        var submitted = await service.SubmitAsync(draft.Id, draft.RowVersion, TestContext.Current.CancellationToken);

        var manager = await fixture.CreateUserAsync("advance-manager@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        await GrantAsync(fixture, owner.Id, manager.Id, TenantMilkCollectionPermission.AdvancesApprove);
        fixture.TenantContext.UserId = manager.Id;
        fixture.TenantContext.IsOwner = false;
        fixture.TenantContext.IsManager = true;
        var managerService = new FarmerAdvanceService(fixture.Db, fixture.TenantContext, permissions);
        var approved = await managerService.ReviewAsync(draft.Id,
            new ReviewFarmerAdvanceRequest(true, 50m, null, submitted.RowVersion), TestContext.Current.CancellationToken);
        Assert.Equal(FarmerAdvanceStatus.Approved, approved.Status);

        fixture.TenantContext.UserId = owner.Id;
        fixture.TenantContext.IsOwner = true;
        fixture.TenantContext.IsManager = false;
        var firstKey = Guid.NewGuid();
        var firstRequest = new RecordFarmerAdvanceDisbursementRequest(firstKey, 30m,
            FarmerAdvanceDisbursementMethod.Cash, new DateOnly(2026, 10, 3), null, null);
        var first = await service.RecordDisbursementAsync(draft.Id, firstRequest, TestContext.Current.CancellationToken);
        var firstRetry = await service.RecordDisbursementAsync(draft.Id, firstRequest, TestContext.Current.CancellationToken);
        Assert.Equal(first.Id, firstRetry.Id);
        await service.RecordDisbursementAsync(draft.Id,
            new RecordFarmerAdvanceDisbursementRequest(Guid.NewGuid(), 20m, FarmerAdvanceDisbursementMethod.BankTransfer,
                new DateOnly(2026, 10, 4), "BANK-001", null), TestContext.Current.CancellationToken);

        await service.SetRecoveryPlanAsync(draft.Id,
            new SetFarmerAdvanceRecoveryPlanRequest(25m, NextCycleStart(),
                (await service.GetAsync(draft.Id, TestContext.Current.CancellationToken))!.RowVersion),
            TestContext.Current.CancellationToken);
        var repaid = await service.RecordManualRepaymentAsync(draft.Id,
            new RecordFarmerAdvanceRepaymentRequest(Guid.NewGuid(), 10m, FarmerAdvanceDisbursementMethod.Cash,
                new DateOnly(2026, 10, 5), null, "Cash repayment"), TestContext.Current.CancellationToken);

        var balance = await service.GetBalanceAsync(farmer.Id, TestContext.Current.CancellationToken);
        Assert.Equal(50m, balance!.TotalDisbursed);
        Assert.Equal(10m, balance.TotalRecovered);
        Assert.Equal(40m, balance.OutstandingAmount);
        Assert.Equal(FarmerAdvanceStatus.PartiallyRecovered, (await service.GetAsync(draft.Id, TestContext.Current.CancellationToken))!.Status);
        Assert.Equal(FarmerLedgerEntryType.AdvanceRepayment,
            (await fixture.Db.FarmerLedgerEntries.SingleAsync(x => x.SourceId == repaid.Id, TestContext.Current.CancellationToken)).EntryType);

        var recovery = new FarmerAdvanceRecoveryService(fixture.Db, fixture.TenantContext, permissions);
        var proposal = await recovery.PreviewSettlementAsync(farmer.Id, NextCycleStart(), 20m,
            TestContext.Current.CancellationToken);
        var proposed = Assert.Single(proposal);
        Assert.Equal(draft.Id, proposed.FarmerAdvanceId);
        Assert.Equal(25m, proposed.CycleLimit);
        Assert.Equal(20m, proposed.ProposedAmount); // capped by available settlement payable
        Assert.Equal(20m, proposed.OutstandingAfter);
        Assert.Equal(2, await fixture.Db.FarmerAdvanceDisbursements.CountAsync(x => x.FarmerAdvanceId == draft.Id,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Settlement_recovery_is_posted_once_and_approved_reversal_restores_cycle_for_replacement()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var farmer = await AddFarmerAsync(fixture, owner.Id, "ADV-002", "9111111002");
        var planCycleStart = NextCycleStart();
        var collection = await AddCollectionAsync(fixture, farmer, owner.Id, planCycleStart.AddDays(1), 100m);
        var permissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        var advanceService = new FarmerAdvanceService(fixture.Db, fixture.TenantContext, permissions);
        var draftAdvance = await advanceService.CreateAsync(farmer.Id,
            new CreateFarmerAdvanceRequest("EMERGENCY", "Emergency", 50m, "Urgent veterinary care", new DateOnly(2026, 10, 2), null),
            TestContext.Current.CancellationToken);
        var submitted = await advanceService.SubmitAsync(draftAdvance.Id, draftAdvance.RowVersion, TestContext.Current.CancellationToken);
        var manager = await fixture.CreateUserAsync("settlement-reversal-manager@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        await GrantAsync(fixture, owner.Id, manager.Id, TenantMilkCollectionPermission.AdvancesApprove);
        await GrantAsync(fixture, owner.Id, manager.Id, TenantMilkCollectionPermission.AdvancesReverse);
        fixture.TenantContext.UserId = manager.Id;
        fixture.TenantContext.IsOwner = false;
        fixture.TenantContext.IsManager = true;
        var managerAdvanceService = new FarmerAdvanceService(fixture.Db, fixture.TenantContext, permissions);
        await managerAdvanceService.ReviewAsync(draftAdvance.Id,
            new ReviewFarmerAdvanceRequest(true, 50m, null, submitted.RowVersion), TestContext.Current.CancellationToken);

        fixture.TenantContext.UserId = owner.Id;
        fixture.TenantContext.IsOwner = true;
        fixture.TenantContext.IsManager = false;
        var currentAdvance = await advanceService.GetAsync(draftAdvance.Id, TestContext.Current.CancellationToken);
        await advanceService.RecordDisbursementAsync(draftAdvance.Id,
            new RecordFarmerAdvanceDisbursementRequest(Guid.NewGuid(), 50m, FarmerAdvanceDisbursementMethod.Cash,
                new DateOnly(2026, 10, 3), null, null), TestContext.Current.CancellationToken);
        currentAdvance = await advanceService.GetAsync(draftAdvance.Id, TestContext.Current.CancellationToken);
        await advanceService.SetRecoveryPlanAsync(draftAdvance.Id,
            new SetFarmerAdvanceRecoveryPlanRequest(20m, planCycleStart, currentAdvance!.RowVersion),
            TestContext.Current.CancellationToken);

        var recoveryService = new FarmerAdvanceRecoveryService(fixture.Db, fixture.TenantContext, permissions);
        var deductions = new SettlementDeductionCoordinator(recoveryService, new FarmerCreditRecoveryService(fixture.Db, fixture.TenantContext, permissions));
        var settlements = new FarmerSettlementService(fixture.Db, fixture.TenantContext, new MilkRateCalculator(fixture.Db), deductions, permissions);
        var draft = await settlements.CreateOrRefreshDraftAsync(farmer.Id, collection.CollectionDate, TestContext.Current.CancellationToken);
        Assert.Equal(20m, draft.AdvanceRecoveryAmount);
        Assert.Single(draft.ProposedAdvanceRecoveries!);
        var finalized = await settlements.FinalizeAsync(draft.Id, draft.RowVersion, TestContext.Current.CancellationToken);
        Assert.Equal(20m, finalized.AdvanceRecoveryAmount);
        Assert.Equal(80m, finalized.PayableAmount);
        Assert.Equal(80m, finalized.OutstandingAmount);
        Assert.Equal(1, await fixture.Db.FarmerAdvanceRecoveries.CountAsync(x => x.FarmerSettlementId == finalized.Id
            && x.Source == FarmerAdvanceRecoverySource.SettlementDeduction, TestContext.Current.CancellationToken));

        var request = await settlements.RequestSettlementReversalAsync(finalized.Id,
            new RequestFarmerSettlementReversalRequest(Guid.NewGuid(), "Cycle needs corrected source values", finalized.RowVersion),
            TestContext.Current.CancellationToken);
        fixture.TenantContext.UserId = manager.Id;
        fixture.TenantContext.IsOwner = false;
        fixture.TenantContext.IsManager = true;
        var managerSettlements = new FarmerSettlementService(fixture.Db, fixture.TenantContext, new MilkRateCalculator(fixture.Db), deductions, permissions);
        var approved = await managerSettlements.ReviewSettlementReversalAsync(request.Id,
            new ReviewFarmerSettlementReversalRequest(true, "Checked source records", request.RowVersion),
            TestContext.Current.CancellationToken);
        Assert.Equal(FarmerSettlementReversalStatus.Approved, approved.Status);
        Assert.Equal(FarmerSettlementStatus.Reversed, (await fixture.Db.FarmerSettlements.SingleAsync(x => x.Id == finalized.Id,
            TestContext.Current.CancellationToken)).Status);
        Assert.Equal(MilkCollectionStatus.Recorded, (await fixture.Db.MilkCollections.SingleAsync(x => x.Id == collection.Id,
            TestContext.Current.CancellationToken)).CollectionStatus);

        fixture.TenantContext.UserId = owner.Id;
        fixture.TenantContext.IsOwner = true;
        fixture.TenantContext.IsManager = false;
        var replacement = await settlements.CreateOrRefreshDraftAsync(farmer.Id, collection.CollectionDate, TestContext.Current.CancellationToken);
        Assert.NotEqual(finalized.Id, replacement.Id);
        Assert.Equal(20m, replacement.AdvanceRecoveryAmount);
        Assert.Equal(0m, await recoveryService.GetSettlementRecoveryTotalAsync(finalized.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Manager_advance_actions_require_the_specific_tenant_permission()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var farmer = await AddFarmerAsync(fixture, owner.Id, "ADV-003", "9111111003");
        var ownerService = new FarmerAdvanceService(fixture.Db, fixture.TenantContext,
            new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext));
        var advance = await ownerService.CreateAsync(farmer.Id,
            new CreateFarmerAdvanceRequest("OTHER", null, 10m, "Test tenant boundary", DateOnly.FromDateTime(DateTime.UtcNow), null),
            TestContext.Current.CancellationToken);
        var manager = await fixture.CreateUserAsync("no-advance-grant@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        fixture.TenantContext.UserId = manager.Id;
        fixture.TenantContext.IsOwner = false;
        fixture.TenantContext.IsManager = true;
        var service = new FarmerAdvanceService(fixture.Db, fixture.TenantContext,
            new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SearchAsync(null, null, null, 1, 25,
            TestContext.Current.CancellationToken));

        fixture.TenantContext.TenantId = Guid.NewGuid();
        fixture.TenantContext.IsManager = false;
        fixture.TenantContext.IsOwner = true;
        Assert.Null(await service.GetAsync(advance.Id, TestContext.Current.CancellationToken));

        fixture.TenantContext.TenantId = fixture.Tenant.Id;
        fixture.TenantContext.IsOwner = false;
        fixture.TenantContext.UserId = (await fixture.CreateUserAsync("advance-collector@example.test", DairyRoles.Collector, fixture.Tenant.Id)).Id;
        fixture.TenantContext.IsCollector = true;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SearchAsync(null, null, null, 1, 25,
            TestContext.Current.CancellationToken));
    }

    private static async Task GrantAsync(IdentityFixture fixture, string ownerId, string managerId,
        TenantMilkCollectionPermission permission)
    {
        fixture.Db.TenantUserPermissionGrants.Add(new TenantUserPermissionGrant
        {
            TenantId = fixture.Tenant.Id, UserId = managerId, Permission = permission,
            GrantedAtUtc = DateTimeOffset.UtcNow, GrantedBy = ownerId
        });
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static DateOnly NextCycleStart()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return FarmerSettlementCycleCalculator.Calculate(today).EndDate.AddDays(1);
    }

    private static async Task<Farmer> AddFarmerAsync(IdentityFixture fixture, string actor, string code, string phone)
    {
        var farmer = new Farmer
        {
            TenantId = fixture.Tenant.Id, FarmerCode = code, FullName = "Advance test farmer", MobileNumber = phone,
            Village = "Rampur", District = "Karnal", State = "Haryana", Pincode = "132001",
            RegistrationDate = new DateOnly(2026, 1, 1), CreatedBy = actor
        };
        fixture.Db.Farmers.Add(farmer);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return farmer;
    }

    private static async Task<MilkCollection> AddCollectionAsync(IdentityFixture fixture, Farmer farmer,
        string actor, DateOnly date, decimal amount)
    {
        var now = DateTimeOffset.UtcNow;
        var collection = new MilkCollection
        {
            TenantId = fixture.Tenant.Id, FarmerId = farmer.Id, CollectionDate = date, CollectionTimeUtc = now,
            ShiftType = ShiftType.Morning, MilkType = MilkType.Cow, QuantityLitres = 10m,
            FatPercentage = 4m, SNFPercentage = 8.5m, RatePerLitre = amount / 10m, TotalAmount = amount,
            PricingStatus = MilkPricingStatus.Priced, CollectionStatus = MilkCollectionStatus.Recorded,
            SyncStatus = MilkCollectionSyncStatus.ServerRecorded, ClientEntryId = Guid.NewGuid(), ServerReceivedAtUtc = now,
            CreatedAtUtc = now, CreatedBy = actor, RowVersion = System.Security.Cryptography.RandomNumberGenerator.GetBytes(8)
        };
        fixture.Db.MilkCollections.Add(collection);
        fixture.Db.FarmerLedgerEntries.Add(new FarmerLedgerEntry
        {
            TenantId = fixture.Tenant.Id, FarmerId = farmer.Id, EntryDate = date,
            EntryType = FarmerLedgerEntryType.MilkEarning, SourceType = FarmerLedgerSourceType.MilkCollection,
            SourceId = collection.Id, CreditAmount = amount, Description = "Milk collection earning", PostedBy = actor
        });
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return collection;
    }
}
