using System.Security.Cryptography;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DairyManagement.Tests;

public sealed class ChillingOperationsFeatureTests
{
    [Fact]
    public async Task Receipt_is_idempotent_dispatch_posts_stock_and_stock_ledger_is_immutable()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var owner = (await fixture.Users.FindByEmailAsync("owner@example.test"))!;
        var permissions = new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext);
        var centreService = new ChillingCentreService(fixture.Db, fixture.TenantContext, permissions, fixture.Users);
        var centre = await centreService.CreateCentreAsync(new CreateChillingCentreRequest(
            "OPS-01", "Operations Centre", "Main road", "Rampur", "Karnal", "Haryana", 29.68m, 76.99m, "9000000000"), Ct);
        var tank = await centreService.CreateTankAsync(centre.Id,
            new CreateMilkStorageTankRequest("TANK-01", "Main tank", 100m, MilkTankCompatibilityPolicy.CowOnly), Ct);
        var farmer = new Farmer
        {
            TenantId = fixture.Tenant.Id, FarmerCode = "OPS-FARMER", FullName = "Test Farmer",
            MobileNumber = "9000000001", Village = "Rampur", District = "Karnal", State = "Haryana",
            Pincode = "132001", RegistrationDate = DateOnly.FromDateTime(DateTime.UtcNow), CreatedBy = owner.Id
        };
        var collection = new MilkCollection
        {
            TenantId = fixture.Tenant.Id, FarmerId = farmer.Id, CollectionDate = DateOnly.FromDateTime(DateTime.UtcNow),
            CollectionTimeUtc = DateTimeOffset.UtcNow, ShiftType = ShiftType.Morning, MilkType = MilkType.Cow,
            QuantityLitres = 10m, FatPercentage = 4m, SNFPercentage = 8.5m,
            PricingStatus = MilkPricingStatus.PendingPricing, CollectionStatus = MilkCollectionStatus.Recorded,
            SyncStatus = MilkCollectionSyncStatus.ServerRecorded, ClientEntryId = Guid.NewGuid(),
            ServerReceivedAtUtc = DateTimeOffset.UtcNow, CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedBy = owner.Id, RowVersion = RandomNumberGenerator.GetBytes(8)
        };
        fixture.Db.Farmers.Add(farmer);
        fixture.Db.MilkCollections.Add(collection);
        await fixture.Db.SaveChangesAsync(Ct);

        var service = new ChillingOperationsService(fixture.Db, fixture.TenantContext, permissions);
        var request = new CreateMilkReceiptRequest(Guid.NewGuid(), centre.Id, tank.Id, "REC-OPS-01", DateTimeOffset.UtcNow,
            [new MilkReceiptSourceRequest(collection.Id, "Collection", collection.Id, MilkType.Cow, 10m, 10m, 0m, 0m, null)],
            "Initial accepted receipt");
        var receipt = await service.PostReceiptAsync(request, Ct);
        var replay = await service.PostReceiptAsync(request, Ct);
        Assert.Equal(receipt.Id, replay.Id);
        Assert.Equal(10m, (await service.GetStockAsync(centre.Id, Ct)).Single().UsableQuantityLitres);
        Assert.Single(await fixture.Db.MilkStockMovements.AsNoTracking().Where(x => x.TenantId == fixture.Tenant.Id).ToListAsync(Ct));

        var draft = await service.CreateDispatchAsync(new CreateMilkDispatchRequest(Guid.NewGuid(), centre.Id, tank.Id,
            "DairyPlant", "PLANT-01", "HR-01-AB-1234", "Test Driver", 4m, "Morning dispatch"), Ct);
        var posted = await service.PostDispatchAsync(draft.Id, draft.RowVersion, Ct);
        Assert.Equal(MilkDispatchStatus.Posted, posted.Status);
        Assert.Equal(6m, (await service.GetStockAsync(centre.Id, Ct)).Single().UsableQuantityLitres);

        var movement = await fixture.Db.MilkStockMovements.SingleAsync(x => x.TenantId == fixture.Tenant.Id
            && x.MovementType == MilkStockMovementType.Receipt, Ct);
        movement.QuantityInLitres = 999m;
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Db.SaveChangesAsync(Ct));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;
}
