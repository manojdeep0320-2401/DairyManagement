using System.Security.Cryptography;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DairyManagement.Tests;

public sealed class FarmerSettlementFeatureTests
{
    [Fact]
    public async Task Draft_reports_pending_pricing_and_review_and_finalization_revalidates()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var farmer = await AddFarmerAsync(fixture, owner.Id);
        var priced = await AddCollectionAsync(fixture, farmer, owner.Id, new DateOnly(2026, 10, 3), 30m);
        var pending = await AddCollectionAsync(fixture, farmer, owner.Id, new DateOnly(2026, 10, 4), null);
        var review = await AddCollectionAsync(fixture, farmer, owner.Id, new DateOnly(2026, 10, 5), 12m,
            status: MilkCollectionStatus.RequiresReview);
        var service = NewService(fixture);

        var draft = await service.CreateOrRefreshDraftAsync(farmer.Id, new DateOnly(2026, 10, 4), TestContext.Current.CancellationToken);

        Assert.Equal(FarmerSettlementStatus.Draft, draft.Status);
        Assert.Single(draft.Lines);
        Assert.Equal(2, draft.Blockers.Count);
        Assert.Contains(draft.Blockers, x => x.CollectionId == pending.Id && x.PricingStatus == MilkPricingStatus.PendingPricing);
        Assert.Contains(draft.Blockers, x => x.CollectionId == review.Id && x.CollectionStatus == MilkCollectionStatus.RequiresReview);
        var error = await Assert.ThrowsAsync<OperationalOperationException>(() => service.FinalizeAsync(
            draft.Id, draft.RowVersion, TestContext.Current.CancellationToken));
        Assert.Contains(pending.Id.ToString(), error.Message);
        Assert.Equal(MilkCollectionStatus.Recorded, (await fixture.Db.MilkCollections.SingleAsync(x => x.Id == priced.Id,
            TestContext.Current.CancellationToken)).CollectionStatus);
    }

    [Fact]
    public async Task Finalized_settlement_records_idempotent_payments_and_multiple_partial_reversals()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var farmer = await AddFarmerAsync(fixture, owner.Id);
        var collection = await AddCollectionAsync(fixture, farmer, owner.Id, new DateOnly(2026, 10, 6), 100m);
        var service = NewService(fixture);
        var draft = await service.CreateOrRefreshDraftAsync(farmer.Id, collection.CollectionDate, TestContext.Current.CancellationToken);
        var finalized = await service.FinalizeAsync(draft.Id, draft.RowVersion, TestContext.Current.CancellationToken);
        Assert.Equal(FarmerSettlementStatus.Finalized, finalized.Status);

        var request = new RecordFarmerPaymentRequest(Guid.NewGuid(), new DateOnly(2026, 10, 10), 40m,
            FarmerPaymentMethod.Cash, null, "part payment");
        var payment = await service.RecordPaymentAsync(finalized.Id, request, TestContext.Current.CancellationToken);
        var retry = await service.RecordPaymentAsync(finalized.Id, request, TestContext.Current.CancellationToken);
        Assert.Equal(payment.Id, retry.Id);
        Assert.Equal(60m, (await service.GetAsync(finalized.Id, TestContext.Current.CancellationToken))!.OutstandingAmount);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.RecordPaymentAsync(finalized.Id,
            request with { IdempotencyKey = Guid.NewGuid(), Amount = 61m }, TestContext.Current.CancellationToken));

        var first = await service.RequestReversalAsync(payment.Id,
            new RequestFarmerPaymentReversalRequest(Guid.NewGuid(), 10m, "Correct one part"), TestContext.Current.CancellationToken);
        var approvedFirst = await service.ReviewReversalAsync(first.Id,
            new ReviewFarmerPaymentReversalRequest(true, "Verified", first.RowVersion), TestContext.Current.CancellationToken);
        Assert.Equal(FarmerPaymentAdjustmentStatus.Approved, approvedFirst.Status);
        var second = await service.RequestReversalAsync(payment.Id,
            new RequestFarmerPaymentReversalRequest(Guid.NewGuid(), 5m, "Correct another part"), TestContext.Current.CancellationToken);
        await service.ReviewReversalAsync(second.Id,
            new ReviewFarmerPaymentReversalRequest(true, "Verified", second.RowVersion), TestContext.Current.CancellationToken);

        var finalState = await service.GetAsync(finalized.Id, TestContext.Current.CancellationToken);
        Assert.Equal(75m, finalState!.OutstandingAmount);
        Assert.Equal(15m, finalState.Payments.Single().ReversedAmount);
        var balance = await fixture.Db.FarmerLedgerEntries.Where(x => x.TenantId == fixture.Tenant.Id && x.FarmerId == farmer.Id)
            .SumAsync(x => x.CreditAmount - x.DebitAmount, TestContext.Current.CancellationToken);
        Assert.Equal(75m, balance);
        Assert.Equal(4, await fixture.Db.FarmerLedgerEntries.CountAsync(x => x.TenantId == fixture.Tenant.Id
            && x.FarmerId == farmer.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Manager_must_have_explicit_payment_permission()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var farmer = await AddFarmerAsync(fixture, owner.Id);
        var collection = await AddCollectionAsync(fixture, farmer, owner.Id, new DateOnly(2026, 10, 6), 30m);
        var ownerService = NewService(fixture);
        var draft = await ownerService.CreateOrRefreshDraftAsync(farmer.Id, collection.CollectionDate, TestContext.Current.CancellationToken);
        var finalized = await ownerService.FinalizeAsync(draft.Id, draft.RowVersion, TestContext.Current.CancellationToken);
        var manager = await fixture.CreateUserAsync("settlement-manager@example.test", "Manager", fixture.Tenant.Id);
        fixture.TenantContext.UserId = manager.Id;
        fixture.TenantContext.IsOwner = false;
        fixture.TenantContext.IsManager = true;
        var managerService = NewService(fixture);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => managerService.RecordPaymentAsync(finalized.Id,
            new RecordFarmerPaymentRequest(Guid.NewGuid(), new DateOnly(2026, 10, 10), 1m, FarmerPaymentMethod.Cash, null, null),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Owner_approved_late_collection_addendum_is_payable_without_changing_finalized_snapshot()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        fixture.TenantContext.IsOwner = true;
        var farmer = await AddFarmerAsync(fixture, owner.Id);
        var original = await AddCollectionAsync(fixture, farmer, owner.Id, new DateOnly(2026, 10, 8), 100m);
        var service = NewService(fixture);
        var draft = await service.CreateOrRefreshDraftAsync(farmer.Id, original.CollectionDate, TestContext.Current.CancellationToken);
        var finalized = await service.FinalizeAsync(draft.Id, draft.RowVersion, TestContext.Current.CancellationToken);
        var late = await AddCollectionAsync(fixture, farmer, owner.Id, new DateOnly(2026, 10, 9), 20m,
            status: MilkCollectionStatus.RequiresReview);
        late.SyncStatus = MilkCollectionSyncStatus.Conflict;
        late.ReviewReasons = "Arrived after finalization";
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var request = new RequestFarmerSettlementAddendumRequest(Guid.NewGuid(), "Collector device synchronized late");
        var pending = await service.RequestLateCollectionAddendumAsync(late.Id, request, TestContext.Current.CancellationToken);
        Assert.Equal(FarmerSettlementAddendumStatus.PendingApproval, pending.Status);
        Assert.Equal(20m, pending.Amount);
        var approved = await service.ReviewSettlementAddendumAsync(pending.Id,
            new ReviewFarmerSettlementAddendumRequest(true, "Verified against route sheet", pending.RowVersion),
            TestContext.Current.CancellationToken);

        Assert.Equal(FarmerSettlementAddendumStatus.Approved, approved.Status);
        var updated = await service.GetAsync(finalized.Id, TestContext.Current.CancellationToken);
        Assert.Equal(100m, updated!.TotalMilkAmount);
        Assert.Equal(120m, updated.PayableAmount);
        Assert.Single(updated.Lines);
        Assert.Equal(20m, updated.ApprovedAddendumAmount);
        Assert.Equal(MilkCollectionStatus.Settled,
            (await fixture.Db.MilkCollections.SingleAsync(x => x.Id == late.Id, TestContext.Current.CancellationToken)).CollectionStatus);

        var payment = await service.RecordPaymentAsync(finalized.Id,
            new RecordFarmerPaymentRequest(Guid.NewGuid(), new DateOnly(2026, 10, 10), 120m, FarmerPaymentMethod.Cash, null, null),
            TestContext.Current.CancellationToken);
        Assert.Equal(120m, payment.Amount);
        Assert.Equal(0m, (await service.GetAsync(finalized.Id, TestContext.Current.CancellationToken))!.OutstandingAmount);
        Assert.Equal(1, await fixture.Db.FarmerLedgerEntries.CountAsync(x => x.TenantId == fixture.Tenant.Id
            && x.SourceType == FarmerLedgerSourceType.Adjustment, TestContext.Current.CancellationToken));
    }

    private static async Task<Farmer> AddFarmerAsync(IdentityFixture fixture, string actor)
    {
        var farmer = new Farmer
        {
            TenantId = fixture.Tenant.Id, FarmerCode = "SET-001", FullName = "Settlement Farmer", MobileNumber = "9111111111",
            Village = "Rampur", District = "Karnal", State = "Haryana", Pincode = "132001",
            RegistrationDate = new DateOnly(2026, 1, 1), CreatedBy = actor
        };
        fixture.Db.Farmers.Add(farmer);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return farmer;
    }

    private static async Task<MilkCollection> AddCollectionAsync(IdentityFixture fixture, Farmer farmer, string actor,
        DateOnly date, decimal? amount, MilkCollectionStatus status = MilkCollectionStatus.Recorded)
    {
        var now = DateTimeOffset.UtcNow;
        var priced = amount.HasValue;
        var collection = new MilkCollection
        {
            TenantId = fixture.Tenant.Id, FarmerId = farmer.Id, CollectionDate = date, CollectionTimeUtc = now,
            ShiftType = ShiftType.Morning, MilkType = MilkType.Cow, QuantityLitres = 10m,
            FatPercentage = 4m, SNFPercentage = 8.5m, RatePerLitre = priced ? amount!.Value / 10m : null,
            TotalAmount = amount, PricingStatus = priced ? MilkPricingStatus.Priced : MilkPricingStatus.PendingPricing,
            CollectionStatus = status, SyncStatus = MilkCollectionSyncStatus.ServerRecorded, ClientEntryId = Guid.NewGuid(),
            ServerReceivedAtUtc = now, CreatedAtUtc = now, CreatedBy = actor, RowVersion = RandomNumberGenerator.GetBytes(8)
        };
        fixture.Db.MilkCollections.Add(collection);
        if (priced && amount!.Value > 0 && status != MilkCollectionStatus.RequiresReview)
        {
            fixture.Db.FarmerLedgerEntries.Add(new FarmerLedgerEntry
            {
                TenantId = fixture.Tenant.Id, FarmerId = farmer.Id, EntryDate = date,
                EntryType = FarmerLedgerEntryType.MilkEarning, SourceType = FarmerLedgerSourceType.MilkCollection,
                SourceId = collection.Id, CreditAmount = amount.Value, Description = "Milk collection earning", PostedBy = actor
            });
        }
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return collection;
    }

    private static FarmerSettlementService NewService(IdentityFixture fixture)
    {
        var permissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        var recovery = new FarmerAdvanceRecoveryService(fixture.Db, fixture.TenantContext, permissions);
        var deductions = new SettlementDeductionCoordinator(recovery, new FarmerCreditRecoveryService(fixture.Db, fixture.TenantContext, permissions));
        return new(fixture.Db, fixture.TenantContext, new MilkRateCalculator(fixture.Db), deductions, permissions);
    }
}
