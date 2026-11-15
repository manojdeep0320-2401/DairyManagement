using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

const string demoTenantCode = "DEMO001";
var connection = "Data Source=(localdb)\\MSSQLLocalDB;Initial Catalog=DairyManagement;Integrated Security=True;Encrypt=True;TrustServerCertificate=True";
var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options;
Guid tenantId;
string ownerId;

await using (var lookup = new ApplicationDbContext(options))
{
    var tenant = await lookup.Tenants.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.TenantCode == demoTenantCode)
        ?? throw new InvalidOperationException($"Demo tenant {demoTenantCode} was not found.");
    tenantId = tenant.Id;
    ownerId = await (from user in lookup.Users
                     join userRole in lookup.UserRoles on user.Id equals userRole.UserId
                     join role in lookup.Roles on userRole.RoleId equals role.Id
                     where user.TenantId == tenantId && user.IsActive && role.Name == "Owner"
                     select user.Id).FirstOrDefaultAsync()
        ?? throw new InvalidOperationException("No active Owner account exists for the demo tenant.");
}

var tenantContext = new DemoTenantContext(ownerId, tenantId);
await using var db = new ApplicationDbContext(options, tenantContext);
var now = DateTimeOffset.UtcNow;
var today = DateOnly.FromDateTime(now.UtcDateTime);
var tomorrow = today.AddDays(1);
var seeded = new List<string>();
var reused = new List<string>();

await using var transaction = await db.Database.BeginTransactionAsync();

var farmer = await db.Farmers.SingleOrDefaultAsync(x => x.FarmerCode == "DEMO-F-001");
if (farmer is null)
{
    farmer = new Farmer
    {
        TenantId = tenantId, FarmerCode = "DEMO-F-001", FullName = "Demo Farmer One", FatherName = "Demo Parent",
        MobileNumber = "9000000011", Address = "Demo farm road", Village = "Demo Meadow", District = "Demo District",
        State = "Demo State", Pincode = "000001", RegistrationDate = today.AddDays(-30), IsActive = true,
        Remarks = "DEMO DATA", CreatedBy = ownerId, CreatedAt = now
    };
    db.Farmers.Add(farmer); seeded.Add("farmer");
}
else reused.Add("farmer");

var secondFarmer = await db.Farmers.SingleOrDefaultAsync(x => x.FarmerCode == "DEMO-F-002");
if (secondFarmer is null)
{
    secondFarmer = new Farmer
    {
        TenantId = tenantId, FarmerCode = "DEMO-F-002", FullName = "Demo Farmer Two", FatherName = "Demo Parent",
        MobileNumber = "9000000012", Address = "Demo village lane", Village = "Demo Meadow", District = "Demo District",
        State = "Demo State", Pincode = "000001", RegistrationDate = today.AddDays(-20), IsActive = true,
        Remarks = "DEMO DATA", CreatedBy = ownerId, CreatedAt = now
    };
    db.Farmers.Add(secondFarmer); seeded.Add("farmer");
}
else reused.Add("second farmer");

var village = await db.Villages.SingleOrDefaultAsync(x => x.VillageName == "Demo Meadow");
if (village is null)
{
    village = new Village { TenantId = tenantId, VillageName = "Demo Meadow", District = "Demo District", State = "Demo State", CreatedBy = ownerId, CreatedAt = now };
    db.Villages.Add(village); seeded.Add("village");
}
else reused.Add("village");

var collector = await db.Collectors.SingleOrDefaultAsync(x => x.CollectorCode == "DEMO-C-001");
if (collector is null)
{
    collector = new Collector
    {
        TenantId = tenantId, CollectorCode = "DEMO-C-001", FullName = "Demo Collector", MobileNumber = "9000000021",
        Village = "Demo Meadow", District = "Demo District", State = "Demo State", Pincode = "000001",
        JoiningDate = today.AddDays(-14), EmploymentType = EmploymentType.Regular, IsActive = true,
        Remarks = "DEMO DATA", CreatedBy = ownerId, CreatedAt = now
    };
    db.Collectors.Add(collector); seeded.Add("collector");
}
else reused.Add("collector");

var route = await db.CollectionRoutes.SingleOrDefaultAsync(x => x.RouteCode == "DEMO-ROUTE-01");
if (route is null)
{
    route = new CollectionRoute { TenantId = tenantId, RouteCode = "DEMO-ROUTE-01", RouteName = "Demo Meadow Route", Description = "DEMO DATA", CreatedBy = ownerId, CreatedAt = now };
    db.CollectionRoutes.Add(route); seeded.Add("collection route");
}
else reused.Add("collection route");

if (!await db.RouteVillages.AnyAsync(x => x.RouteId == route.Id && x.VillageId == village.Id))
{
    db.RouteVillages.Add(new RouteVillage { TenantId = tenantId, RouteId = route.Id, VillageId = village.Id, StopOrder = 1, CreatedBy = ownerId, CreatedAt = now });
    seeded.Add("route village");
}
else reused.Add("route village");

if (!await db.CollectorRouteAssignments.AnyAsync(x => x.CollectorId == collector.Id && x.RouteId == route.Id && x.ShiftType == ShiftType.Morning && x.IsActive))
{
    db.CollectorRouteAssignments.Add(new CollectorRouteAssignment
    {
        TenantId = tenantId, CollectorId = collector.Id, RouteId = route.Id, ShiftType = ShiftType.Morning,
        EffectiveFrom = today.AddDays(-7), IsActive = true, CreatedBy = ownerId, CreatedAt = now
    });
    seeded.Add("collector route assignment");
}
else reused.Add("collector route assignment");

var cowEntryKey = Guid.Parse("a2d38cb6-8e36-4db7-9764-1a7000000001");
var cowCollection = await db.MilkCollections.SingleOrDefaultAsync(x => x.ClientEntryId == cowEntryKey);
if (cowCollection is null)
{
    cowCollection = new MilkCollection
    {
        TenantId = tenantId, FarmerId = farmer.Id, CollectorId = collector.Id, RouteId = route.Id,
        CollectionDate = today, CollectionTimeUtc = now, ShiftType = ShiftType.Morning, MilkType = MilkType.Cow,
        QuantityLitres = 12.4m, FatPercentage = 4.1m, SNFPercentage = 8.6m,
        PricingStatus = MilkPricingStatus.PendingPricing, CollectionStatus = MilkCollectionStatus.Recorded,
        SyncStatus = MilkCollectionSyncStatus.ServerRecorded, LocationCaptureStatus = GpsCaptureStatus.NotProvided,
        ClientEntryId = cowEntryKey, DeviceId = "DEMO-SEED", ClientCreatedAtUtc = now, ServerReceivedAtUtc = now,
        CreatedAtUtc = now, CreatedBy = ownerId
    };
    db.MilkCollections.Add(cowCollection); seeded.Add("cow milk collection");
}
else reused.Add("cow milk collection");

if (!await db.MilkQualityStandards.AnyAsync(x => x.MilkType == MilkType.Cow && x.VersionNumber == 9901))
{
    db.MilkQualityStandards.Add(new MilkQualityStandard
    {
        TenantId = tenantId, MilkType = MilkType.Cow, VersionNumber = 9901, EffectiveFrom = today,
        Status = MilkQualityStandardStatus.Draft, MinimumFatPercentage = 3m, MaximumFatPercentage = 6m,
        MinimumSNFPercentage = 7m, MaximumSNFPercentage = 10m, MinimumTemperatureCelsius = 0m,
        MaximumTemperatureCelsius = 8m, Notes = "DEMO DATA - draft quality standard",
        CreatedBy = ownerId, CreatedAtUtc = now
    });
    seeded.Add("draft milk quality standard");
}
else reused.Add("draft milk quality standard");

if (!await db.MilkQualitySamples.AnyAsync(x => x.SampleNumber == "DEMO-QS-0001"))
{
    db.MilkQualitySamples.Add(new MilkQualitySample
    {
        TenantId = tenantId, MilkCollectionId = cowCollection.Id, IdempotencyKey = Guid.Parse("a2d38cb6-8e36-4db7-9764-1a7000000003"),
        SampleNumber = "DEMO-QS-0001", SampleType = MilkQualitySampleType.Routine,
        Status = MilkQualitySampleStatus.AwaitingTest, CollectedAtUtc = now, CollectedBy = ownerId,
        Notes = "DEMO DATA - sample awaiting test", CreatedAtUtc = now, CreatedBy = ownerId
    });
    seeded.Add("milk quality sample");
}
else reused.Add("milk quality sample");

var buffaloEntryKey = Guid.Parse("a2d38cb6-8e36-4db7-9764-1a7000000002");
var buffaloCollection = await db.MilkCollections.SingleOrDefaultAsync(x => x.ClientEntryId == buffaloEntryKey);
if (buffaloCollection is null)
{
    buffaloCollection = new MilkCollection
    {
        TenantId = tenantId, FarmerId = farmer.Id, CollectorId = collector.Id, RouteId = route.Id,
        CollectionDate = today, CollectionTimeUtc = now.AddMinutes(10), ShiftType = ShiftType.Morning, MilkType = MilkType.Buffalo,
        QuantityLitres = 8.6m, FatPercentage = 6.8m, SNFPercentage = 9.1m,
        PricingStatus = MilkPricingStatus.PendingPricing, CollectionStatus = MilkCollectionStatus.Recorded,
        SyncStatus = MilkCollectionSyncStatus.ServerRecorded, LocationCaptureStatus = GpsCaptureStatus.NotProvided,
        ClientEntryId = buffaloEntryKey, DeviceId = "DEMO-SEED", ClientCreatedAtUtc = now.AddMinutes(10), ServerReceivedAtUtc = now,
        CreatedAtUtc = now, CreatedBy = ownerId
    };
    db.MilkCollections.Add(buffaloCollection); seeded.Add("buffalo milk collection");
}
else reused.Add("buffalo milk collection");

if (!await db.MilkRateCharts.AnyAsync(x => x.ChartCode == "DEMO-COW-FIXED-01"))
{
    var chart = new MilkRateChart
    {
        TenantId = tenantId, ChartCode = "DEMO-COW-FIXED-01", ChartName = "Demo Cow Fixed Rate",
        MilkType = MilkType.Cow, PricingMethod = MilkPricingMethod.FixedRate, EffectiveFromUtc = now,
        Status = MilkRateChartStatus.Draft, VersionNumber = 1, CreatedAtUtc = now, UpdatedAtUtc = now,
        CreatedBy = ownerId, UpdatedBy = ownerId,
        Details = [new MilkRateChartDetail { TenantId = tenantId, SortOrder = 1, RatePerLitre = 40.00m, CreatedAtUtc = now }]
    };
    db.MilkRateCharts.Add(chart); seeded.Add("draft milk rate chart");
}
else reused.Add("draft milk rate chart");

if (!await db.MilkRateCharts.AnyAsync(x => x.ChartCode == "DEMO-BUFFALO-FIXED-01"))
{
    var chart = new MilkRateChart
    {
        TenantId = tenantId, ChartCode = "DEMO-BUFFALO-FIXED-01", ChartName = "Demo Buffalo Fixed Rate",
        MilkType = MilkType.Buffalo, PricingMethod = MilkPricingMethod.FixedRate, EffectiveFromUtc = now,
        Status = MilkRateChartStatus.Draft, VersionNumber = 1, CreatedAtUtc = now, UpdatedAtUtc = now,
        CreatedBy = ownerId, UpdatedBy = ownerId,
        Details = [new MilkRateChartDetail { TenantId = tenantId, SortOrder = 1, RatePerLitre = 48.00m, CreatedAtUtc = now }]
    };
    db.MilkRateCharts.Add(chart); seeded.Add("draft buffalo rate chart");
}
else reused.Add("draft buffalo rate chart");

if (!await db.FarmerAdvances.AnyAsync(x => x.AdvanceNumber == "DEMO-ADV-0001"))
{
    db.FarmerAdvances.Add(new FarmerAdvance
    {
        TenantId = tenantId, FarmerId = farmer.Id, AdvanceNumber = "DEMO-ADV-0001", AdvanceTypeCode = "GENERAL",
        AdvanceTypeName = "General", RequestedAmount = 1500m, Purpose = "DEMO DATA - sample advance request",
        RequestDate = today, Status = FarmerAdvanceStatus.Draft, CreatedAtUtc = now, CreatedBy = ownerId
    });
    seeded.Add("draft farmer advance request");
}
else reused.Add("draft farmer advance request");

var inventoryCategory = await db.InventoryCategories.SingleOrDefaultAsync(x => x.Name == "Demo Cattle Feed");
if (inventoryCategory is null)
{
    inventoryCategory = new InventoryCategory { TenantId = tenantId, Name = "Demo Cattle Feed", Description = "DEMO DATA", IsMedicine = false, CreatedBy = ownerId, CreatedAtUtc = now };
    db.InventoryCategories.Add(inventoryCategory); seeded.Add("inventory category");
}
else reused.Add("inventory category");

var feedProduct = await db.InventoryProducts.SingleOrDefaultAsync(x => x.ProductCode == "DEMO-FEED-25KG");
if (feedProduct is null)
{
    feedProduct = new InventoryProduct
    {
        TenantId = tenantId, CategoryId = inventoryCategory.Id, ProductCode = "DEMO-FEED-25KG", Name = "Demo Cattle Feed Bag",
        BaseUnit = "KG", PurchasePricePerBaseUnit = 10m, SellingPricePerBaseUnit = 12m,
        MinimumStockBaseUnits = 25m, IsActive = true, CreatedBy = ownerId, CreatedAtUtc = now,
        Units = [new InventoryProductUnit { TenantId = tenantId, UnitCode = "BAG", UnitName = "25 kg bag", BaseUnitsPerUnit = 25m }]
    };
    db.InventoryProducts.Add(feedProduct); seeded.Add("inventory product");
}
else reused.Add("inventory product");

var supplier = await db.InventorySuppliers.SingleOrDefaultAsync(x => x.SupplierCode == "DEMO-SUP-001");
if (supplier is null)
{
    supplier = new InventorySupplier
    {
        TenantId = tenantId, SupplierCode = "DEMO-SUP-001", Name = "Demo Feed Supplier", Phone = "9000000031",
        Address = "Demo market", IsActive = true, CreatedBy = ownerId, CreatedAtUtc = now
    };
    db.InventorySuppliers.Add(supplier);
    seeded.Add("inventory supplier");
}
else reused.Add("inventory supplier");

if (!await db.InventoryPurchases.AnyAsync(x => x.InvoiceNumber == "DEMO-PUR-0001"))
{
    var purchase = new InventoryPurchase
    {
        TenantId = tenantId, SupplierId = supplier.Id, InvoiceNumber = "DEMO-PUR-0001", PurchaseDate = today,
        Status = InventoryDocumentStatus.Draft, Subtotal = 500m, TaxAmount = 0m, DiscountAmount = 0m,
        TotalAmount = 500m, AmountPaid = 0m, PaymentStatus = "Unpaid", Remarks = "DEMO DATA - draft purchase",
        CreatedBy = ownerId, CreatedAtUtc = now, IdempotencyKey = Guid.Parse("a2d38cb6-8e36-4db7-9764-1a7000000012"),
        Lines = [new InventoryPurchaseLine
        {
            TenantId = tenantId, ProductId = feedProduct.Id, UnitCode = "BAG", Quantity = 2m,
            BaseQuantity = 50m, UnitCost = 250m, DiscountAmount = 0m, TaxRatePercent = 0m,
            TaxAmount = 0m, NetCostExcludingTax = 500m
        }]
    };
    db.InventoryPurchases.Add(purchase); seeded.Add("draft inventory purchase");
}
else reused.Add("draft inventory purchase");

var centre = await db.ChillingCentres.SingleOrDefaultAsync(x => x.CentreCode == "DEMO-CC-001");
if (centre is null)
{
    centre = new ChillingCentre
    {
        TenantId = tenantId, CentreCode = "DEMO-CC-001", CentreName = "Demo North Chilling Centre",
        Address = "Demo dairy road", Village = "Demo Meadow", District = "Demo District", State = "Demo State",
        ContactNumber = "9000000041", IsActive = true, CreatedBy = ownerId, CreatedAtUtc = now
    };
    db.ChillingCentres.Add(centre); seeded.Add("chilling centre");
}
else reused.Add("chilling centre");

var tank = await db.MilkStorageTanks.SingleOrDefaultAsync(x => x.ChillingCentreId == centre.Id && x.TankCode == "DEMO-TANK-01");
if (tank is null)
{
    tank = new MilkStorageTank
    {
        TenantId = tenantId, ChillingCentreId = centre.Id, TankCode = "DEMO-TANK-01", TankName = "Demo Cow Tank",
        CapacityLitres = 2000m, CompatibilityPolicy = MilkTankCompatibilityPolicy.CowOnly, IsActive = true,
        CreatedBy = ownerId, CreatedAtUtc = now
    };
    db.MilkStorageTanks.Add(tank); seeded.Add("milk storage tank");
}
else reused.Add("milk storage tank");

if (!await db.TankTemperatureReadings.AnyAsync(x => x.TankId == tank.Id && x.IdempotencyKey == Guid.Parse("a2d38cb6-8e36-4db7-9764-1a7000000011")))
{
    db.TankTemperatureReadings.Add(new TankTemperatureReading
    {
        TenantId = tenantId, TankId = tank.Id, TemperatureCelsius = 4.2m, MeasuredAtUtc = now,
        EnteredAtUtc = now, EnteredBy = ownerId, Source = TankTemperatureReadingSource.Manual,
        IdempotencyKey = Guid.Parse("a2d38cb6-8e36-4db7-9764-1a7000000011"), Remarks = "DEMO DATA"
    });
    seeded.Add("tank temperature reading");
}
else reused.Add("tank temperature reading");

var worker = await db.Workers.SingleOrDefaultAsync(x => x.WorkerCode == "DEMO-W-001");
if (worker is null)
{
    worker = new Worker
    {
        TenantId = tenantId, WorkerCode = "DEMO-W-001", FullName = "Demo Dairy Worker", MobileNumber = "9000000051",
        WorkerType = WorkerType.Collector, CollectorId = collector.Id, PrimaryCentreId = centre.Id,
        JoiningDate = today.AddDays(-12), EmploymentStatus = WorkerEmploymentStatus.Active, CreatedBy = ownerId, CreatedAtUtc = now
    };
    db.Workers.Add(worker); seeded.Add("worker");
}
else reused.Add("worker");

var shift = await db.WorkShifts.SingleOrDefaultAsync(x => x.ShiftCode == "DEMO-MORNING");
if (shift is null)
{
    shift = new WorkShift
    {
        TenantId = tenantId, ShiftCode = "DEMO-MORNING", ShiftName = "Demo Morning Shift",
        StartLocalTime = new TimeOnly(5, 30), EndLocalTime = new TimeOnly(13, 30), GracePeriodMinutes = 10,
        IsActive = true, CreatedBy = ownerId, CreatedAtUtc = now
    };
    db.WorkShifts.Add(shift); seeded.Add("work shift");
}
else reused.Add("work shift");

var shiftAssignment = await db.WorkerShiftAssignments.SingleOrDefaultAsync(x => x.WorkerId == worker.Id && x.ShiftId == shift.Id && x.EffectiveFrom == today.AddDays(-7));
if (shiftAssignment is null)
{
    shiftAssignment = new WorkerShiftAssignment
    {
        TenantId = tenantId, WorkerId = worker.Id, ShiftId = shift.Id, EffectiveFrom = today.AddDays(-7),
        AllowMultipleShifts = false, AssignedBy = ownerId, AssignedAtUtc = now
    };
    db.WorkerShiftAssignments.Add(shiftAssignment); seeded.Add("worker shift assignment");
}
else reused.Add("worker shift assignment");

var occurrence = await db.WorkerShiftOccurrences.SingleOrDefaultAsync(x => x.WorkerId == worker.Id && x.ShiftAssignmentId == shiftAssignment.Id && x.BusinessDate == today);
if (occurrence is null)
{
    var shiftStart = new DateTimeOffset(today.ToDateTime(shift.StartLocalTime), TimeSpan.FromHours(5.5));
    occurrence = new WorkerShiftOccurrence
    {
        TenantId = tenantId, WorkerId = worker.Id, ShiftAssignmentId = shiftAssignment.Id, BusinessDate = today,
        StartsAtUtc = shiftStart.ToUniversalTime(), EndsAtUtc = shiftStart.AddHours(8).ToUniversalTime(), CreatedAtUtc = now
    };
    db.WorkerShiftOccurrences.Add(occurrence); seeded.Add("worker shift occurrence");
}
else reused.Add("worker shift occurrence");

if (!await db.WorkerAttendances.AnyAsync(x => x.ShiftOccurrenceId == occurrence.Id))
{
    db.WorkerAttendances.Add(new WorkerAttendance
    {
        TenantId = tenantId, WorkerId = worker.Id, ShiftOccurrenceId = occurrence.Id, Status = WorkerAttendanceStatus.Present,
        CheckInMethod = WorkerAttendanceMethod.Manual, CheckOutMethod = WorkerAttendanceMethod.Manual,
        CheckInAtUtc = occurrence.StartsAtUtc.AddMinutes(2), CheckOutAtUtc = occurrence.EndsAtUtc.AddMinutes(-5),
        WorkedMinutes = 473, LateMinutes = 2, EarlyDepartureMinutes = 5, OvertimeMinutes = 0,
        Remarks = "DEMO DATA", CreatedBy = ownerId, CreatedAtUtc = now
    });
    seeded.Add("worker attendance");
}
else reused.Add("worker attendance");

var expenseCategory = await db.ExpenseCategories.SingleOrDefaultAsync(x => x.CategoryCode == "DEMO-UTIL");
if (expenseCategory is null)
{
    expenseCategory = new ExpenseCategory { TenantId = tenantId, CategoryCode = "DEMO-UTIL", Name = "Demo Utilities", IsActive = true, CreatedBy = ownerId, CreatedAtUtc = now };
    db.ExpenseCategories.Add(expenseCategory); seeded.Add("expense category");
}
else reused.Add("expense category");

if (!await db.DairyExpenses.AnyAsync(x => x.ExpenseNumber == "DEMO-EXP-0001"))
{
    var expense = new DairyExpense
    {
        TenantId = tenantId, ExpenseNumber = "DEMO-EXP-0001", ExpenseDate = today, CategoryId = expenseCategory.Id,
        Description = "DEMO DATA - sample electricity expense", AmountBeforeTax = 1000m, TaxAmount = 0m,
        TotalAmount = 1000m, CurrencyCode = "INR", Status = DairyExpenseStatus.Draft, IdempotencyKey = Guid.Parse("a2d38cb6-8e36-4db7-9764-1a7000000021"),
        SourceType = "Manual", CreatedBy = ownerId, CreatedAtUtc = now
    };
    db.DairyExpenses.Add(expense); seeded.Add("draft dairy expense");
}
else reused.Add("draft dairy expense");

var customer = await db.DistributionCustomers.SingleOrDefaultAsync(x => x.CustomerCode == "DEMO-SHOP-001");
if (customer is null)
{
    customer = new DistributionCustomer
    {
        TenantId = tenantId, CustomerCode = "DEMO-SHOP-001", CustomerName = "Demo Corner Shop",
        CustomerType = DistributionCustomerType.Shop, MobileNumber = "9000000061", NormalizedMobileNumber = "9000000061",
        BillingAddress = "Demo market", CreditLimit = 5000m, PaymentTermsDays = 7, IsActive = true, CreatedBy = ownerId, CreatedAtUtc = now
    };
    db.DistributionCustomers.Add(customer); seeded.Add("distribution customer");
}
else reused.Add("distribution customer");

var customerAddress = await db.DistributionCustomerAddresses.SingleOrDefaultAsync(x => x.CustomerId == customer.Id && x.Label == "Demo Shop");
if (customerAddress is null)
{
    customerAddress = new DistributionCustomerAddress
    {
        TenantId = tenantId, CustomerId = customer.Id, Label = "Demo Shop", AddressLine = "1 Demo Market Road",
        City = "Demo Town", District = "Demo District", State = "Demo State", PostalCode = "000001", IsDefault = true, IsActive = true
    };
    db.DistributionCustomerAddresses.Add(customerAddress); seeded.Add("distribution customer address");
}
else reused.Add("distribution customer address");

var milkProduct = await db.MilkProducts.SingleOrDefaultAsync(x => x.ProductCode == "DEMO-COW-MILK");
if (milkProduct is null)
{
    milkProduct = new MilkProduct
    {
        TenantId = tenantId, ProductCode = "DEMO-COW-MILK", ProductName = "Demo Cow Milk",
        MilkType = MilkType.Cow, UnitOfMeasure = "Litre", RequiresMixedBatch = false, IsActive = true, CreatedBy = ownerId, CreatedAtUtc = now
    };
    db.MilkProducts.Add(milkProduct); seeded.Add("distribution milk product");
}
else reused.Add("distribution milk product");

var sellingRate = await db.CustomerSellingRates.SingleOrDefaultAsync(x => x.CustomerId == customer.Id && x.ProductId == milkProduct.Id && x.EffectiveFrom == today);
if (sellingRate is null)
{
    sellingRate = new CustomerSellingRate
    {
        TenantId = tenantId, CustomerId = customer.Id, ProductId = milkProduct.Id, RatePerLitre = 56m,
        EffectiveFrom = today, Status = SellingRateStatus.Draft, VersionNumber = 1, CreatedBy = ownerId, CreatedAtUtc = now
    };
    db.CustomerSellingRates.Add(sellingRate); seeded.Add("draft distribution selling rate");
}
else reused.Add("draft distribution selling rate");

if (!await db.CustomerOrders.AnyAsync(x => x.OrderNumber == "DEMO-ORD-0001"))
{
    var order = new CustomerOrder
    {
        TenantId = tenantId, OrderNumber = "DEMO-ORD-0001", CustomerId = customer.Id, DeliveryAddressId = customerAddress.Id,
        DeliveryDate = tomorrow, ShiftType = ShiftType.Morning, Status = CustomerOrderStatus.Draft,
        CustomerNameSnapshot = customer.CustomerName, AddressSnapshot = customerAddress.AddressLine,
        IdempotencyKey = Guid.Parse("a2d38cb6-8e36-4db7-9764-1a7000000031"), Notes = "DEMO DATA", CreatedBy = ownerId, CreatedAtUtc = now
    };
    var orderItem = new CustomerOrderItem
    {
        TenantId = tenantId, ProductId = milkProduct.Id, OrderedQuantityLitres = 10m, RateSnapshot = 56m,
        SellingRateId = sellingRate.Id, ProductNameSnapshot = milkProduct.ProductName
    };
    db.CustomerOrders.Add(order);
    db.CustomerOrderItems.Add(orderItem);
    orderItem.CustomerOrderId = order.Id;
    seeded.Add("draft distribution order");
}
else reused.Add("draft distribution order");

var breed = await db.AnimalBreeds.SingleOrDefaultAsync(x => x.BreedName == "Demo Crossbreed");
if (breed is null)
{
    breed = new AnimalBreed { TenantId = tenantId, Species = AnimalSpecies.Cow, BreedName = "Demo Crossbreed", Code = "DEMO-CROSS", IsActive = true, CreatedBy = ownerId, CreatedAtUtc = now };
    db.AnimalBreeds.Add(breed); seeded.Add("animal breed");
}
else reused.Add("animal breed");

var animal = await db.Animals.SingleOrDefaultAsync(x => x.NormalizedTagNumber == "DEMO-AN-001");
if (animal is null)
{
    animal = new Animal
    {
        TenantId = tenantId, FarmerId = farmer.Id, BreedId = breed.Id, AnimalTagNumber = "DEMO-AN-001",
        NormalizedTagNumber = "DEMO-AN-001", Species = AnimalSpecies.Cow, Sex = AnimalSex.Female,
        DateOfBirth = today.AddYears(-4), IsDateOfBirthEstimated = true, AcquisitionDate = today.AddYears(-2),
        Status = AnimalStatus.Active, IsActive = true, Notes = "DEMO DATA", CreatedBy = ownerId, CreatedAtUtc = now
    };
    db.Animals.Add(animal); seeded.Add("farmer animal");
}
else reused.Add("farmer animal");

if (!await db.AnimalCareSchedules.AnyAsync(x => x.AnimalId == animal.Id && x.CareName == "Demo annual vaccination"))
{
    db.AnimalCareSchedules.Add(new AnimalCareSchedule
    {
        TenantId = tenantId, AnimalId = animal.Id, Type = AnimalCareScheduleType.Vaccination,
        CareName = "Demo annual vaccination", NextDueDate = today.AddDays(21), ReminderLeadDays = 7,
        IsActive = true, CreatedBy = ownerId, CreatedAtUtc = now
    });
    seeded.Add("animal care schedule");
}
else reused.Add("animal care schedule");

var demoHealthRecords = await db.AnimalHealthRecords
    .Where(x => x.AnimalId == animal.Id && x.VisitDate == today && x.Notes == "DEMO DATA - unconfirmed sample record")
    .OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).ToListAsync();
if (demoHealthRecords.Count == 0)
{
    db.AnimalHealthRecords.Add(new AnimalHealthRecord
    {
        TenantId = tenantId, AnimalId = animal.Id, VisitDate = today, FarmerReportedSymptoms = "Routine demo wellness check",
        ClinicalObservations = "No abnormal signs recorded", Status = AnimalHealthRecordStatus.Draft,
        Notes = "DEMO DATA - unconfirmed sample record", CreatedBy = ownerId, CreatedAtUtc = now
    });
    seeded.Add("draft animal health record");
}
else reused.Add("draft animal health record");

var loadSeedCount = await Load250SeedData.SeedAsync(db, tenantId, ownerId, today, now);
if (seeded.Count > 0 || loadSeedCount > 0)
{
    await db.SaveChangesAsync();
}
await transaction.CommitAsync();

Console.WriteLine($"Demo data run finished for tenant {demoTenantCode}.");
Console.WriteLine($"Inserted {seeded.Count} demo record(s).");
if (loadSeedCount > 0) Console.WriteLine($"Inserted {loadSeedCount:N0} LOAD250 records in 48 operational tables (250 per table).");
else Console.WriteLine("The 250-row-per-table LOAD250 dataset was already present; no new rows were added.");
foreach (var item in seeded) Console.WriteLine($"  + {item}");
if (reused.Count > 0) Console.WriteLine($"Skipped {reused.Count} records that were already present.");

internal sealed class DemoTenantContext(string userId, Guid tenantId) : ITenantContext
{
    public string? UserId => userId;
    public Guid? TenantId => tenantId;
    public bool IsPlatformAdmin => false;
    public bool IsOwner => true;
}
