using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DairyManagement.Tests;

public sealed class LivestockFeatureTests
{
    [Fact]
    public async Task Registers_cow_and_buffalo_for_same_farmer_and_rejects_duplicate_active_tag()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var context = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id, IsOwner = true };
        var farmer = await AddFarmerAsync(fixture, owner.Id, "LIV001", "Livestock Farmer");
        var service = NewService(fixture, context);

        var cow = await service.RegisterAnimalAsync(new AnimalRegistrationRequest(farmer.Id, "EAR-01", AnimalSpecies.Cow,
            AnimalSex.Female, null, null, false, null, null), TestContext.Current.CancellationToken);
        var buffalo = await service.RegisterAnimalAsync(new AnimalRegistrationRequest(farmer.Id, "EAR-02", AnimalSpecies.Buffalo,
            AnimalSex.Female, null, null, false, null, null), TestContext.Current.CancellationToken);

        Assert.Equal(AnimalSpecies.Cow, cow.Species);
        Assert.Equal(AnimalSpecies.Buffalo, buffalo.Species);
        Assert.Equal(2, await fixture.Db.Animals.CountAsync(x => x.FarmerId == farmer.Id));
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.RegisterAnimalAsync(
            new AnimalRegistrationRequest(farmer.Id, "ear-01", AnimalSpecies.Cow, AnimalSex.Female,
                null, null, false, null, null), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Breed_and_official_identification_are_tenant_scoped_and_saved_with_animal()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var context = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id, IsOwner = true };
        var farmer = await AddFarmerAsync(fixture, owner.Id, "LIV006", "Identified Farmer");
        var service = NewService(fixture, context);
        var breed = await service.CreateBreedAsync(new AnimalBreedRequest(AnimalSpecies.Cow, "Test Dairy Breed", "TDB"),
            TestContext.Current.CancellationToken);
        var registered = await service.RegisterAnimalAsync(new AnimalRegistrationRequest(farmer.Id, "TAG-ID-01",
            AnimalSpecies.Cow, AnimalSex.Female, breed.Id, null, false, null, null,
            [new AnimalIdentificationRequest(AnimalIdentificationType.OfficialId, "IND-ANIMAL-2468", "State registry", true)]),
            TestContext.Current.CancellationToken);

        var profile = await service.GetAnimalAsync(registered.Id, TestContext.Current.CancellationToken);
        Assert.NotNull(profile);
        Assert.Equal("Test Dairy Breed", profile.Animal.BreedName);
        var identification = Assert.Single(profile.Identifications);
        Assert.Equal("IND-ANIMAL-2468", identification.Value);
        Assert.Equal("State registry", identification.Issuer);
        Assert.Contains(await service.GetBreedsAsync(AnimalSpecies.Cow, TestContext.Current.CancellationToken), x => x.Id == breed.Id);
    }

    [Fact]
    public async Task Animal_profile_is_not_visible_from_another_tenant_context()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var context = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id, IsOwner = true };
        var farmer = await AddFarmerAsync(fixture, owner.Id, "LIV002", "Scoped Farmer");
        var service = NewService(fixture, context);
        var animal = await service.RegisterAnimalAsync(new AnimalRegistrationRequest(farmer.Id, "SAFE-01", AnimalSpecies.Cow,
            AnimalSex.Female, null, null, false, null, null), TestContext.Current.CancellationToken);

        context.TenantId = Guid.NewGuid();
        Assert.Null(await service.GetAnimalAsync(animal.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Manager_without_explicit_livestock_grant_cannot_transfer_ownership()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var ownerContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id, IsOwner = true };
        var farmer = await AddFarmerAsync(fixture, owner.Id, "LIV004", "Current Farmer");
        var newFarmer = await AddFarmerAsync(fixture, owner.Id, "LIV005", "Future Farmer");
        var animalService = NewService(fixture, ownerContext);
        var animal = await animalService.RegisterAnimalAsync(new AnimalRegistrationRequest(farmer.Id, "MOVE-01",
            AnimalSpecies.Cow, AnimalSex.Female, null, null, false, null, null), TestContext.Current.CancellationToken);
        var manager = await fixture.CreateUserAsync("livestock-manager@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        var managerContext = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = manager.Id, IsManager = true };
        var managerService = NewService(fixture, managerContext);
        var profile = await animalService.GetAnimalAsync(animal.Id, TestContext.Current.CancellationToken);
        Assert.NotNull(profile);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => managerService.TransferAnimalAsync(animal.Id,
            new AnimalOwnershipTransferRequest(newFarmer.Id, Today(), "Owner change approved", Guid.NewGuid(), profile.RowVersion),
            TestContext.Current.CancellationToken));

        var transferKey = Guid.NewGuid();
        await animalService.TransferAnimalAsync(animal.Id,
            new AnimalOwnershipTransferRequest(newFarmer.Id, Today(), "Owner approved transfer", transferKey, profile.RowVersion),
            TestContext.Current.CancellationToken);
        Assert.Equal(newFarmer.Id, (await animalService.GetAnimalAsync(animal.Id, TestContext.Current.CancellationToken))!.Animal.FarmerId);
        Assert.Contains(await fixture.Db.AnimalOwnershipHistory.AsNoTracking().Where(x => x.IdempotencyKey == transferKey).ToListAsync(),
            x => x.PreviousFarmerId == farmer.Id && x.NewFarmerId == newFarmer.Id);
    }

    [Fact]
    public async Task Clinical_diagnosis_cannot_be_added_or_confirmed_by_owner()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var context = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id, IsOwner = true };
        var farmer = await AddFarmerAsync(fixture, owner.Id, "LIV007", "Clinical Farmer");
        var service = NewService(fixture, context);
        var animal = await service.RegisterAnimalAsync(new AnimalRegistrationRequest(farmer.Id, "CLIN-01",
            AnimalSpecies.Buffalo, AnimalSex.Female, null, null, false, null, null), TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateHealthRecordAsync(
            new AnimalHealthRecordRequest(animal.Id, Today(), "Farmer reported fever", null, "Possible diagnosis", null,
                null, null, null), TestContext.Current.CancellationToken));
        var draft = await service.CreateHealthRecordAsync(new AnimalHealthRecordRequest(animal.Id, Today(),
            "Farmer reported reduced appetite", null, null, null, null, null, "Observation only"),
            TestContext.Current.CancellationToken);
        Assert.Equal(AnimalHealthRecordStatus.Draft, draft.Status);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ConfirmClinicalRecordAsync(draft.Id,
            new AnimalClinicalConfirmationRequest(draft.RowVersion, "Owner cannot clinically confirm"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Verified_veterinarian_can_confirm_clinical_record_with_explicit_permission()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var context = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id, IsOwner = true };
        var farmer = await AddFarmerAsync(fixture, owner.Id, "LIV009", "Vet Review Farmer");
        var service = NewService(fixture, context);
        var animal = await service.RegisterAnimalAsync(new AnimalRegistrationRequest(farmer.Id, "VET-01",
            AnimalSpecies.Cow, AnimalSex.Female, null, null, false, null, null), TestContext.Current.CancellationToken);
        var vetUser = await fixture.CreateUserAsync("verified-vet@example.test", DairyRoles.Veterinarian, fixture.Tenant.Id);
        var vet = await service.RegisterVeterinaryProfessionalAsync(new VeterinaryProfessionalRequest(vetUser.Id,
            "VET-REG-009", "State Veterinary Council", null), TestContext.Current.CancellationToken);
        var credential = await fixture.Db.VeterinaryProfessionals.SingleAsync(x => x.Id == vet.Id, TestContext.Current.CancellationToken);
        await service.ReviewVeterinaryCredentialAsync(vet.Id, new VeterinaryCredentialReviewRequest(true,
            "Credential checked by Owner", Convert.ToBase64String(credential.RowVersion)), TestContext.Current.CancellationToken);
        var grants = new TenantMilkCollectionPermissionService(fixture.Db, context);
        await grants.GrantAsync(new TenantPermissionGrantRequest(vetUser.Id,
            TenantMilkCollectionPermission.LivestockRecordHealthObservation), TestContext.Current.CancellationToken);
        await grants.GrantAsync(new TenantPermissionGrantRequest(vetUser.Id,
            TenantMilkCollectionPermission.LivestockConfirmClinicalRecord), TestContext.Current.CancellationToken);

        context.UserId = vetUser.Id;
        context.IsOwner = false;
        context.IsVeterinarian = true;
        var veterinarianService = NewService(fixture, context);
        var draft = await veterinarianService.CreateHealthRecordAsync(new AnimalHealthRecordRequest(animal.Id, Today(),
            "Farmer reported cough", "Examination recorded", "Confirmed clinical finding", "Treatment as prescribed",
            vet.Id, Today().AddDays(5), "Follow-up requested"), TestContext.Current.CancellationToken);
        var confirmed = await veterinarianService.ConfirmClinicalRecordAsync(draft.Id,
            new AnimalClinicalConfirmationRequest(draft.RowVersion, "Examination and diagnosis confirmed"),
            TestContext.Current.CancellationToken);

        Assert.Equal(AnimalHealthRecordStatus.Confirmed, confirmed.Status);
        Assert.Equal("Confirmed clinical finding", confirmed.Diagnosis);
        Assert.Equal("Test User", confirmed.VeterinarianName);
    }

    [Fact]
    public async Task Due_care_alert_generation_is_idempotent_and_read_state_is_tracked()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var context = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id, IsOwner = true };
        var farmer = await AddFarmerAsync(fixture, owner.Id, "LIV010", "Alert Farmer");
        var service = NewService(fixture, context);
        var animal = await service.RegisterAnimalAsync(new AnimalRegistrationRequest(farmer.Id, "ALERT-01",
            AnimalSpecies.Buffalo, AnimalSex.Female, null, null, false, null, null), TestContext.Current.CancellationToken);
        await service.CreateCareScheduleAsync(new AnimalCareScheduleRequest(animal.Id, AnimalCareScheduleType.Vaccination,
            "Veterinary-approved vaccine", Today().AddDays(6), 7, null), TestContext.Current.CancellationToken);

        var firstGenerated = await service.GenerateDueAlertsAsync(TestContext.Current.CancellationToken);
        var secondGenerated = await service.GenerateDueAlertsAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, firstGenerated);
        Assert.Equal(0, secondGenerated);
        var alert = Assert.Single(await service.GetAlertsAsync(false, TestContext.Current.CancellationToken));
        Assert.False(alert.IsRead);
        await service.MarkAlertReadAsync(alert.Id, TestContext.Current.CancellationToken);
        Assert.True(Assert.Single(await service.GetAlertsAsync(false, TestContext.Current.CancellationToken)).IsRead);
    }

    [Fact]
    public async Task Animal_photos_are_validated_and_cannot_be_read_from_another_tenant()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var context = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id, IsOwner = true };
        var farmer = await AddFarmerAsync(fixture, owner.Id, "LIV008", "Photo Farmer");
        var service = NewService(fixture, context);
        var animal = await service.RegisterAnimalAsync(new AnimalRegistrationRequest(farmer.Id, "PHOTO-01",
            AnimalSpecies.Cow, AnimalSex.Female, null, null, false, null, null), TestContext.Current.CancellationToken);
        var bytes = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 0 };
        var photo = await service.AddAnimalPhotoAsync(animal.Id, "image/png", bytes, TestContext.Current.CancellationToken);

        Assert.Equal("image/png", photo.ContentType);
        Assert.Equal(bytes, (await service.GetAnimalPhotoAsync(photo.Id, TestContext.Current.CancellationToken))!.Content);
        await Assert.ThrowsAsync<OperationalOperationException>(() => service.AddAnimalPhotoAsync(animal.Id,
            "image/png", [0, 1, 2], TestContext.Current.CancellationToken));
        context.TenantId = Guid.NewGuid();
        Assert.Null(await service.GetAnimalPhotoAsync(photo.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Mixed_collection_overlapping_with_withdrawal_is_held_and_linked_with_estimated_volume()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);
        var context = new TestTenantContext { TenantId = fixture.Tenant.Id, UserId = owner.Id, IsOwner = true };
        var farmer = await AddFarmerAsync(fixture, owner.Id, "LIV003", "Withdrawal Farmer");
        var animalService = NewService(fixture, context);
        var animal = await animalService.RegisterAnimalAsync(new AnimalRegistrationRequest(farmer.Id, "WITHDRAW-01",
            AnimalSpecies.Cow, AnimalSex.Female, null, null, false, null, null), TestContext.Current.CancellationToken);
        var date = Today();
        fixture.Db.MilkWithdrawalRestrictions.Add(new MilkWithdrawalRestriction
        {
            TenantId = fixture.Tenant.Id, AnimalId = animal.Id, TreatmentId = Guid.NewGuid(),
            PrescribedByVeterinarianId = Guid.NewGuid(), RestrictionStartAtUtc = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            RestrictionEndAtUtc = date.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), Reason = "Test restriction",
            Status = MilkWithdrawalStatus.Active, CreatedBy = owner.Id
        });
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var collections = new MilkCollectionService(fixture.Db, context, new MilkRateCalculator(fixture.Db));
        await collections.SaveSettingsAsync(Rules(), TestContext.Current.CancellationToken);
        var result = await collections.CreateAsync(new CreateMilkCollectionRequest(farmer.Id, date, ShiftType.Morning,
            MilkType.Cow, 12m, 4m, 8.5m, null, null, Guid.NewGuid(), AnimalSourceStatus: AnimalMilkSourceStatus.MixedUnknown),
            TestContext.Current.CancellationToken);

        Assert.True(result.Collection.IsWithdrawalHold);
        Assert.Equal(MilkCollectionStatus.RequiresReview, result.Collection.CollectionStatus);
        var declaration = await fixture.Db.RestrictedMilkDeclarations.SingleAsync(x => x.MilkCollectionId == result.Collection.Id);
        Assert.Equal(RestrictedMilkReviewStatus.Pending, declaration.ReviewStatus);
        var link = await fixture.Db.MilkWithdrawalBatchLinks.SingleAsync(x => x.MilkCollectionId == result.Collection.Id);
        Assert.True(link.QuantityIsEstimated);
        Assert.Equal(12m, link.QuantityLitres);

        var unrestrictedAnimal = await animalService.RegisterAnimalAsync(new AnimalRegistrationRequest(farmer.Id, "WITHDRAW-02",
            AnimalSpecies.Cow, AnimalSex.Female, null, null, false, null, null), TestContext.Current.CancellationToken);
        var allocated = await collections.CreateAsync(new CreateMilkCollectionRequest(farmer.Id, date, ShiftType.Evening,
            MilkType.Cow, 8m, 4m, 8.5m, null, null, Guid.NewGuid(),
            AnimalSourceStatus: AnimalMilkSourceStatus.KnownAnimalContributions, AnimalAllocationComplete: true,
            AnimalContributions: [new MilkAnimalContributionRequest(unrestrictedAnimal.Id, 8m)]), TestContext.Current.CancellationToken);
        Assert.False(allocated.Collection.IsWithdrawalHold);
        Assert.Equal(8m, await fixture.Db.AnimalMilkProductionRecords.Where(x => x.MilkCollectionId == allocated.Collection.Id)
            .SumAsync(x => x.QuantityLitres));
    }

    private static LivestockService NewService(IdentityFixture fixture, TestTenantContext context)
    {
        var permissions = new TenantMilkCollectionPermissionService(fixture.Db, context);
        var inventory = new InventoryService(fixture.Db, context, permissions);
        return new LivestockService(fixture.Db, context, permissions, fixture.Users, inventory, new InMemoryHealthArtifactStorage());
    }

    private static async Task<Farmer> AddFarmerAsync(IdentityFixture fixture, string ownerId, string code, string name)
    {
        var farmer = new Farmer { TenantId = fixture.Tenant.Id, FarmerCode = code, FullName = name,
            MobileNumber = $"+919{Random.Shared.NextInt64(100000000, 999999999)}", Village = "Rampur", District = "Karnal", State = "Haryana",
            Pincode = "132001", RegistrationDate = Today(), CreatedBy = ownerId };
        fixture.Db.Farmers.Add(farmer);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return farmer;
    }

    private static DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,
        TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata")).DateTime);

    private static MilkCollectionSettingsRequest Rules() => new("Asia/Kolkata", 3, 0,
        2m, 8m, 3m, 6m, 7m, 12m, 8m, 10m, 60m, TenantGpsPolicy.Optional, null, 90);

    private sealed class InMemoryHealthArtifactStorage : IAnimalHealthArtifactStorage
    {
        private readonly Dictionary<string, byte[]> _files = [];
        public Task<string> StoreAsync(Guid tenantId, Guid artifactId, byte[] content, CancellationToken ct)
        { var key = $"{tenantId:N}/{artifactId:N}"; _files[key] = content.ToArray(); return Task.FromResult(key); }
        public Task<byte[]?> ReadAsync(string storageKey, CancellationToken ct)
            => Task.FromResult(_files.TryGetValue(storageKey, out var content) ? content.ToArray() : null);
        public Task DeleteAsync(string storageKey, CancellationToken ct) { _files.Remove(storageKey); return Task.CompletedTask; }
    }
}
