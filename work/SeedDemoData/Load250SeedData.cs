using System.Security.Cryptography;
using System.Text;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

internal static class Load250SeedData
{
    private const int RowCount = 250;
    private const string Prefix = "LOAD250";

    public static async Task<int> SeedAsync(ApplicationDbContext db, Guid tenantId, string ownerId,
        DateOnly today, DateTimeOffset now)
    {
        var existingFarmers = await db.Farmers.CountAsync(x => x.FarmerCode.StartsWith(Prefix + "-F-"));
        if (existingFarmers > 0)
        {
            var existingCollections = await db.MilkCollections.CountAsync(x => x.DeviceId == Prefix + "-SEED");
            if (existingFarmers == RowCount && existingCollections == RowCount) return 0;
            throw new InvalidOperationException("A partial LOAD250 batch exists. No additional data was written; inspect the LOAD250-prefixed rows before retrying.");
        }

        var firstNames = new[] { "Aarav", "Vivaan", "Aditya", "Vihaan", "Arjun", "Sai", "Reyansh", "Ayaan", "Krishna", "Ishaan", "Anaya", "Diya", "Aadhya", "Saanvi", "Pari", "Myra", "Aarohi", "Anika", "Kavya", "Ira" };
        var lastNames = new[] { "Patel", "Shah", "Desai", "Mehta", "Joshi", "Rao", "Nair", "Iyer", "Singh", "Kumar", "Verma", "Mistry", "Panchal", "Trivedi", "Gandhi", "Reddy", "Kulkarni", "Sharma", "Jain", "Chauhan" };
        var villageNames = new[] { "Anandpura", "Nandigram", "Shantipur", "Rampura", "Devnagar", "Keshavpura", "Sundarpur", "Navapura", "Madhavgram", "Amrutpura" };
        var districts = new[] { "Anand", "Kheda", "Vadodara", "Ahmedabad", "Mehsana", "Panchmahal", "Sabarkantha", "Surendranagar", "Bharuch", "Rajkot" };

        var farmers = new Farmer[RowCount];
        var collectors = new Collector[RowCount];
        var routes = new CollectionRoute[RowCount];
        var villages = new Village[RowCount];
        var routeVillages = new RouteVillage[RowCount];
        var collectorAssignments = new CollectorRouteAssignment[RowCount];
        var collections = new MilkCollection[RowCount];
        var charts = new MilkRateChart[RowCount];
        var chartDetails = new MilkRateChartDetail[RowCount];
        var advances = new FarmerAdvance[RowCount];
        var inventoryCategories = new InventoryCategory[RowCount];
        var inventoryProducts = new InventoryProduct[RowCount];
        var inventoryUnits = new InventoryProductUnit[RowCount];
        var inventorySuppliers = new InventorySupplier[RowCount];
        var purchases = new InventoryPurchase[RowCount];
        var purchaseLines = new InventoryPurchaseLine[RowCount];
        var qualityStandards = new MilkQualityStandard[RowCount];
        var qualitySamples = new MilkQualitySample[RowCount];
        var centres = new ChillingCentre[RowCount];
        var tanks = new MilkStorageTank[RowCount];
        var temperatureReadings = new TankTemperatureReading[RowCount];
        var receipts = new MilkReceipt[RowCount];
        var receiptSources = new MilkReceiptSource[RowCount];
        var batches = new MilkBatch[RowCount];
        var batchSources = new MilkBatchSource[RowCount];
        var workers = new Worker[RowCount];
        var shifts = new WorkShift[RowCount];
        var worksiteAssignments = new WorkerWorksiteAssignment[RowCount];
        var shiftAssignments = new WorkerShiftAssignment[RowCount];
        var occurrences = new WorkerShiftOccurrence[RowCount];
        var attendances = new WorkerAttendance[RowCount];
        var expenseCategories = new ExpenseCategory[RowCount];
        var vehicles = new ExpenseVehicle[RowCount];
        var expenses = new DairyExpense[RowCount];
        var expenseAllocations = new ExpenseAllocation[RowCount];
        var customers = new DistributionCustomer[RowCount];
        var customerAddresses = new DistributionCustomerAddress[RowCount];
        var milkProducts = new MilkProduct[RowCount];
        var sellingRates = new CustomerSellingRate[RowCount];
        var orders = new CustomerOrder[RowCount];
        var orderItems = new CustomerOrderItem[RowCount];
        var deliveryRoutes = new DeliveryRoute[RowCount];
        var deliveryStops = new DeliveryRouteStop[RowCount];
        var breeds = new AnimalBreed[RowCount];
        var animals = new Animal[RowCount];
        var identifications = new AnimalIdentification[RowCount];
        var careSchedules = new AnimalCareSchedule[RowCount];
        var healthRecords = new AnimalHealthRecord[RowCount];

        for (var zero = 0; zero < RowCount; zero++)
        {
            var n = zero + 1;
            var code = n.ToString("D4");
            var day = today.AddDays(-zero);
            var stamp = now.AddDays(-zero);
            var district = districts[zero % districts.Length];
            var given = firstNames[zero % firstNames.Length];
            var surname = lastNames[(zero * 7) % lastNames.Length];
            var villageName = $"{villageNames[zero % villageNames.Length]} {n:D3}";

            farmers[zero] = new Farmer
            {
                TenantId = tenantId, FarmerCode = $"{Prefix}-F-{code}", FullName = $"{given} {surname} Demo {code}",
                FatherName = $"{lastNames[(zero + 5) % lastNames.Length]} Demo", MobileNumber = $"91{90_000_000 + n:D8}",
                Address = $"House {n}, Dairy Road, {villageName}", Village = villageName, District = district,
                State = "Gujarat", Pincode = $"38{(1000 + n % 8999):D4}", RegistrationDate = today.AddDays(-180 - zero),
                IsActive = true, Remarks = "Synthetic LOAD250 demo record", CreatedBy = ownerId, CreatedAt = stamp
            };
            collectors[zero] = new Collector
            {
                TenantId = tenantId, CollectorCode = $"{Prefix}-C-{code}", FullName = $"{firstNames[(zero + 3) % firstNames.Length]} {surname} Collector {code}",
                MobileNumber = $"92{90_000_000 + n:D8}", Village = villageName, District = district, State = "Gujarat",
                Pincode = $"38{(1000 + n % 8999):D4}", JoiningDate = today.AddDays(-300 - zero), EmploymentType = EmploymentType.Regular,
                IsActive = true, Remarks = "Synthetic LOAD250 demo record", CreatedBy = ownerId, CreatedAt = stamp
            };
            routes[zero] = new CollectionRoute
            {
                TenantId = tenantId, RouteCode = $"{Prefix}-R-{code}", RouteName = $"{villageName} Morning Route",
                Description = "Synthetic demo route", IsActive = true, CreatedBy = ownerId, CreatedAt = stamp
            };
            villages[zero] = new Village
            {
                TenantId = tenantId, VillageName = villageName, District = district, State = "Gujarat",
                IsActive = true, CreatedBy = ownerId, CreatedAt = stamp
            };
            routeVillages[zero] = new RouteVillage
            {
                TenantId = tenantId, RouteId = routes[zero].Id, VillageId = villages[zero].Id, StopOrder = 1,
                IsActive = true, CreatedBy = ownerId, CreatedAt = stamp
            };
            collectorAssignments[zero] = new CollectorRouteAssignment
            {
                TenantId = tenantId, CollectorId = collectors[zero].Id, RouteId = routes[zero].Id,
                ShiftType = ShiftType.Morning, EffectiveFrom = today.AddDays(-300), IsActive = true,
                CreatedBy = ownerId, CreatedAt = stamp
            };

            var milkType = zero % 2 == 0 ? MilkType.Cow : MilkType.Buffalo;
            var quantity = milkType == MilkType.Cow ? 11.5m + (zero % 17) * 0.25m : 8.5m + (zero % 13) * 0.3m;
            var fat = milkType == MilkType.Cow ? 3.5m + (zero % 10) * 0.1m : 6.0m + (zero % 10) * 0.1m;
            collections[zero] = new MilkCollection
            {
                TenantId = tenantId, FarmerId = farmers[zero].Id, CollectorId = collectors[zero].Id, RouteId = routes[zero].Id,
                CollectionDate = day, CollectionTimeUtc = stamp, ShiftType = zero % 3 == 0 ? ShiftType.Evening : ShiftType.Morning,
                MilkType = milkType, QuantityLitres = quantity, FatPercentage = fat, SNFPercentage = 8.1m + (zero % 9) * 0.1m,
                PricingStatus = MilkPricingStatus.PendingPricing, CollectionStatus = MilkCollectionStatus.Recorded,
                SyncStatus = MilkCollectionSyncStatus.ServerRecorded, LocationCaptureStatus = GpsCaptureStatus.NotProvided,
                GpsPolicyRevision = 1, ClientEntryId = StableGuid("collection", n), DeviceId = Prefix + "-SEED",
                ClientCreatedAtUtc = stamp, ServerReceivedAtUtc = stamp, CreatedAtUtc = stamp, CreatedBy = ownerId
            };
            var chartMilkType = milkType;
            charts[zero] = new MilkRateChart
            {
                TenantId = tenantId, ChartCode = $"{Prefix}-RATE-{code}", ChartName = $"Demo {chartMilkType} Fixed Rate {code}",
                MilkType = chartMilkType, PricingMethod = MilkPricingMethod.FixedRate, EffectiveFromUtc = stamp,
                Status = MilkRateChartStatus.Draft, VersionNumber = 1, CreatedAtUtc = stamp, UpdatedAtUtc = stamp,
                CreatedBy = ownerId, UpdatedBy = ownerId
            };
            chartDetails[zero] = new MilkRateChartDetail
            {
                TenantId = tenantId, MilkRateChartId = charts[zero].Id, SortOrder = 1,
                RatePerLitre = milkType == MilkType.Cow ? 38m + (zero % 8) : 45m + (zero % 8), CreatedAtUtc = stamp
            };
            advances[zero] = new FarmerAdvance
            {
                TenantId = tenantId, FarmerId = farmers[zero].Id, AdvanceNumber = $"{Prefix}-ADV-{code}",
                AdvanceTypeCode = "GENERAL", AdvanceTypeName = "General", RequestedAmount = 500m + zero * 10m,
                Purpose = "Synthetic demo request; not approved or disbursed", RequestDate = day,
                Status = FarmerAdvanceStatus.Draft, CreatedAtUtc = stamp, CreatedBy = ownerId
            };

            inventoryCategories[zero] = new InventoryCategory
            {
                TenantId = tenantId, Name = $"{Prefix} Feed Category {code}", Description = "Synthetic feed catalog category",
                IsMedicine = false, IsActive = true, CreatedAtUtc = stamp, CreatedBy = ownerId
            };
            inventoryProducts[zero] = new InventoryProduct
            {
                TenantId = tenantId, CategoryId = inventoryCategories[zero].Id, ProductCode = $"{Prefix}-FEED-{code}",
                Name = $"Balanced Cattle Feed {code}", BaseUnit = "KG", PurchasePricePerBaseUnit = 18m + zero % 5,
                SellingPricePerBaseUnit = 22m + zero % 5, TaxRatePercent = 0m, TracksBatch = false, TracksExpiry = false,
                MinimumStockBaseUnits = 25m, IsActive = true, CreatedAtUtc = stamp, CreatedBy = ownerId
            };
            inventoryUnits[zero] = new InventoryProductUnit
            {
                TenantId = tenantId, ProductId = inventoryProducts[zero].Id, UnitCode = "BAG", UnitName = "25 kg bag", BaseUnitsPerUnit = 25m
            };
            inventorySuppliers[zero] = new InventorySupplier
            {
                TenantId = tenantId, SupplierCode = $"{Prefix}-SUP-{code}", Name = $"Gujarat Feed Cooperative {code}",
                Phone = $"93{90_000_000 + n:D8}", Address = $"Industrial Estate, {district}, Gujarat", IsActive = true,
                CreatedAtUtc = stamp, CreatedBy = ownerId
            };
            var bagPrice = 450m + (zero % 20) * 5m;
            purchases[zero] = new InventoryPurchase
            {
                TenantId = tenantId, SupplierId = inventorySuppliers[zero].Id, InvoiceNumber = $"{Prefix}-PUR-{code}",
                PurchaseDate = day, Status = InventoryDocumentStatus.Draft, Subtotal = bagPrice * 2m, TaxAmount = 0m,
                DiscountAmount = 0m, TotalAmount = bagPrice * 2m, AmountPaid = 0m, PaymentStatus = "Unpaid",
                Remarks = "Synthetic draft; not posted to stock", CreatedBy = ownerId, CreatedAtUtc = stamp,
                IdempotencyKey = StableGuid("purchase", n)
            };
            purchaseLines[zero] = new InventoryPurchaseLine
            {
                TenantId = tenantId, PurchaseId = purchases[zero].Id, ProductId = inventoryProducts[zero].Id,
                UnitCode = "BAG", Quantity = 2m, BaseQuantity = 50m, UnitCost = bagPrice, DiscountAmount = 0m,
                TaxRatePercent = 0m, TaxAmount = 0m, NetCostExcludingTax = bagPrice * 2m
            };

            var standardMilk = zero % 2 == 0 ? MilkType.Cow : MilkType.Buffalo;
            qualityStandards[zero] = new MilkQualityStandard
            {
                TenantId = tenantId, MilkType = standardMilk, VersionNumber = 20000 + n, EffectiveFrom = day,
                Status = MilkQualityStandardStatus.Draft, MinimumFatPercentage = standardMilk == MilkType.Cow ? 3m : 5m,
                MaximumFatPercentage = standardMilk == MilkType.Cow ? 6m : 10m, MinimumSNFPercentage = 7m,
                MaximumSNFPercentage = 10m, MinimumTemperatureCelsius = 0m, MaximumTemperatureCelsius = 8m,
                Notes = "Synthetic draft quality standard", CreatedAtUtc = stamp, CreatedBy = ownerId
            };
            qualitySamples[zero] = new MilkQualitySample
            {
                TenantId = tenantId, MilkCollectionId = collections[zero].Id, IdempotencyKey = StableGuid("quality-sample", n),
                SampleNumber = $"{Prefix}-QS-{code}", SampleType = MilkQualitySampleType.Routine,
                Status = MilkQualitySampleStatus.AwaitingTest, CollectedAtUtc = stamp, CollectedBy = ownerId,
                Notes = "Synthetic sample awaiting lab test", CreatedAtUtc = stamp, CreatedBy = ownerId
            };

            centres[zero] = new ChillingCentre
            {
                TenantId = tenantId, CentreCode = $"{Prefix}-CC-{code}", CentreName = $"{villageName} Chilling Point",
                Address = $"Main Dairy Road, {villageName}", Village = villageName, District = district, State = "Gujarat",
                ContactNumber = $"94{90_000_000 + n:D8}", IsActive = true, CreatedAtUtc = stamp, CreatedBy = ownerId
            };
            tanks[zero] = new MilkStorageTank
            {
                TenantId = tenantId, ChillingCentreId = centres[zero].Id, TankCode = $"{Prefix}-T-{code}",
                TankName = $"Bulk Cooler {code}", CapacityLitres = 2000m + (zero % 10) * 500m,
                CompatibilityPolicy = MilkTankCompatibilityPolicy.MixedAllowed, IsActive = true,
                CreatedAtUtc = stamp, CreatedBy = ownerId
            };
            temperatureReadings[zero] = new TankTemperatureReading
            {
                TenantId = tenantId, TankId = tanks[zero].Id, TemperatureCelsius = 3.5m + (zero % 12) * 0.1m,
                MeasuredAtUtc = stamp, EnteredAtUtc = stamp, EnteredBy = ownerId, Source = TankTemperatureReadingSource.Manual,
                IdempotencyKey = StableGuid("tank-reading", n), Remarks = "Synthetic equipment reading"
            };
            var received = decimal.Round(quantity, 3);
            receipts[zero] = new MilkReceipt
            {
                TenantId = tenantId, ReceiptNumber = $"{Prefix}-REC-{code}", CentreId = centres[zero].Id, TankId = tanks[zero].Id,
                Status = MilkReceiptStatus.Draft, QualityStatus = MilkReceiptQualityStatus.PendingQuality,
                ReceivedQuantityLitres = received, ReceivedAtUtc = stamp, ReceivedBy = ownerId,
                IdempotencyKey = StableGuid("receipt", n), Remarks = "Synthetic draft receipt; not posted"
            };
            batches[zero] = new MilkBatch
            {
                TenantId = tenantId, BatchNumber = $"{Prefix}-BATCH-{code}", CentreId = centres[zero].Id,
                MilkType = milkType, IsMixed = false, QualityStatus = MilkBatchQualityStatus.Quarantined,
                OriginalQuantityLitres = received, CreatedAtUtc = stamp, CreatedBy = ownerId
            };
            receiptSources[zero] = new MilkReceiptSource
            {
                TenantId = tenantId, ReceiptId = receipts[zero].Id, MilkCollectionId = collections[zero].Id,
                SourceType = "MilkCollection", SourceReferenceId = collections[zero].Id, MilkType = milkType,
                ReceivedQuantityLitres = received, AcceptedQuantityLitres = 0m, HeldQuantityLitres = received,
                RejectedQuantityLitres = 0m, BatchId = batches[zero].Id, DiscrepancyReason = "Awaiting quality clearance"
            };
            batchSources[zero] = new MilkBatchSource
            {
                TenantId = tenantId, BatchId = batches[zero].Id, MilkCollectionId = collections[zero].Id,
                SourceType = "MilkCollection", SourceReferenceId = collections[zero].Id, OriginalQuantityLitres = received
            };

            workers[zero] = new Worker
            {
                TenantId = tenantId, WorkerCode = $"{Prefix}-W-{code}", FullName = $"{given} {surname} Dairy Worker {code}",
                MobileNumber = $"95{90_000_000 + n:D8}", WorkerType = WorkerType.Other, CollectorId = collectors[zero].Id,
                PrimaryCentreId = centres[zero].Id, JoiningDate = today.AddDays(-300 - zero),
                EmploymentStatus = WorkerEmploymentStatus.Active, CreatedBy = ownerId, CreatedAtUtc = stamp
            };
            shifts[zero] = new WorkShift
            {
                TenantId = tenantId, ShiftCode = $"{Prefix}-SH-{code}", ShiftName = $"Dairy Shift {code}",
                StartLocalTime = new TimeOnly(5, 30), EndLocalTime = new TimeOnly(13, 30), GracePeriodMinutes = 10,
                IsActive = true, CreatedBy = ownerId, CreatedAtUtc = stamp
            };
            worksiteAssignments[zero] = new WorkerWorksiteAssignment
            {
                TenantId = tenantId, WorkerId = workers[zero].Id, Kind = WorkerAssignmentKind.Route,
                RouteId = routes[zero].Id, EffectiveFrom = today.AddDays(-300), AssignedBy = ownerId, AssignedAtUtc = stamp
            };
            shiftAssignments[zero] = new WorkerShiftAssignment
            {
                TenantId = tenantId, WorkerId = workers[zero].Id, ShiftId = shifts[zero].Id,
                EffectiveFrom = today.AddDays(-300), AllowMultipleShifts = false, AssignedBy = ownerId, AssignedAtUtc = stamp
            };
            var businessDay = today.AddDays(-zero);
            var localStart = new DateTimeOffset(businessDay.ToDateTime(shifts[zero].StartLocalTime), TimeSpan.FromHours(5.5));
            occurrences[zero] = new WorkerShiftOccurrence
            {
                TenantId = tenantId, WorkerId = workers[zero].Id, ShiftAssignmentId = shiftAssignments[zero].Id,
                BusinessDate = businessDay, StartsAtUtc = localStart.ToUniversalTime(), EndsAtUtc = localStart.AddHours(8).ToUniversalTime(),
                CreatedAtUtc = stamp
            };
            attendances[zero] = new WorkerAttendance
            {
                TenantId = tenantId, WorkerId = workers[zero].Id, ShiftOccurrenceId = occurrences[zero].Id,
                Status = WorkerAttendanceStatus.Present, CheckInMethod = WorkerAttendanceMethod.Manual,
                CheckOutMethod = WorkerAttendanceMethod.Manual, CheckInAtUtc = occurrences[zero].StartsAtUtc.AddMinutes(5),
                CheckOutAtUtc = occurrences[zero].EndsAtUtc.AddMinutes(-5), WorkedMinutes = 470, LateMinutes = 5,
                EarlyDepartureMinutes = 5, OvertimeMinutes = 0, Remarks = "Synthetic attendance sample",
                CreatedBy = ownerId, CreatedAtUtc = stamp
            };

            expenseCategories[zero] = new ExpenseCategory
            {
                TenantId = tenantId, CategoryCode = $"{Prefix}-EXCAT-{code}", Name = $"{Prefix} Dairy Operations {code}",
                IsActive = true, CreatedAtUtc = stamp, CreatedBy = ownerId
            };
            vehicles[zero] = new ExpenseVehicle
            {
                TenantId = tenantId, VehicleCode = $"{Prefix}-VEH-{code}", RegistrationNumber = $"GJ-{zero % 40 + 1:D2}-DEMO-{n:D4}",
                Description = "Synthetic dairy utility vehicle", IsActive = true, CreatedAtUtc = stamp, CreatedBy = ownerId
            };
            var expenseAmount = 750m + (zero % 250) * 10m;
            expenses[zero] = new DairyExpense
            {
                TenantId = tenantId, ExpenseNumber = $"{Prefix}-EXP-{code}", ExpenseDate = day,
                CategoryId = expenseCategories[zero].Id, VendorId = inventorySuppliers[zero].Id,
                Description = "Synthetic draft utilities and farm operations expense", AmountBeforeTax = expenseAmount,
                TaxAmount = 0m, TotalAmount = expenseAmount, CurrencyCode = "INR", Status = DairyExpenseStatus.Draft,
                IdempotencyKey = StableGuid("expense", n), SourceType = "Manual", CreatedBy = ownerId, CreatedAtUtc = stamp
            };
            expenseAllocations[zero] = new ExpenseAllocation
            {
                TenantId = tenantId, ExpenseId = expenses[zero].Id, CentreId = centres[zero].Id,
                RouteId = routes[zero].Id, VehicleId = vehicles[zero].Id, AllocatedAmount = expenseAmount
            };

            customers[zero] = new DistributionCustomer
            {
                TenantId = tenantId, CustomerCode = $"{Prefix}-CUS-{code}", CustomerName = $"{villageName} Dairy Retailer {code}",
                CustomerType = DistributionCustomerType.Shop, MobileNumber = $"96{90_000_000 + n:D8}",
                NormalizedMobileNumber = $"96{90_000_000 + n:D8}", Email = $"retailer{code}@example.invalid",
                BillingAddress = $"Market Road, {villageName}, {district}", CreditLimit = 0m, PaymentTermsDays = 0,
                IsCreditSuspended = false, IsActive = true, CreatedAtUtc = stamp, CreatedBy = ownerId
            };
            customerAddresses[zero] = new DistributionCustomerAddress
            {
                TenantId = tenantId, CustomerId = customers[zero].Id, Label = "Main Shop",
                AddressLine = $"Shop {n}, Market Road, {villageName}", City = villageName, District = district,
                State = "Gujarat", PostalCode = farmers[zero].Pincode, IsDefault = true, IsActive = true
            };
            milkProducts[zero] = new MilkProduct
            {
                TenantId = tenantId, ProductCode = $"{Prefix}-MILK-{code}", ProductName = $"Pasteurised {milkType} Milk {code}",
                MilkType = milkType, UnitOfMeasure = "Litre", RequiresMixedBatch = false,
                IsActive = true, CreatedAtUtc = stamp, CreatedBy = ownerId
            };
            sellingRates[zero] = new CustomerSellingRate
            {
                TenantId = tenantId, CustomerId = customers[zero].Id, ProductId = milkProducts[zero].Id,
                RatePerLitre = milkType == MilkType.Cow ? 54m + zero % 9 : 62m + zero % 9,
                EffectiveFrom = day, Status = SellingRateStatus.Draft, VersionNumber = 1,
                CreatedBy = ownerId, CreatedAtUtc = stamp
            };
            orders[zero] = new CustomerOrder
            {
                TenantId = tenantId, OrderNumber = $"{Prefix}-ORD-{code}", CustomerId = customers[zero].Id,
                DeliveryAddressId = customerAddresses[zero].Id, DeliveryDate = today.AddDays(1 + zero % 30),
                ShiftType = zero % 2 == 0 ? ShiftType.Morning : ShiftType.Evening, Status = CustomerOrderStatus.Draft,
                CustomerNameSnapshot = customers[zero].CustomerName, AddressSnapshot = customerAddresses[zero].AddressLine,
                IdempotencyKey = StableGuid("order", n), Notes = "Synthetic draft customer order",
                CreatedBy = ownerId, CreatedAtUtc = stamp
            };
            orderItems[zero] = new CustomerOrderItem
            {
                TenantId = tenantId, CustomerOrderId = orders[zero].Id, ProductId = milkProducts[zero].Id,
                OrderedQuantityLitres = 10m + zero % 15, DispatchedQuantityLitres = 0m,
                DeliveredQuantityLitres = 0m, ReturnedQuantityLitres = 0m,
                RateSnapshot = sellingRates[zero].RatePerLitre, SellingRateId = sellingRates[zero].Id,
                ProductNameSnapshot = milkProducts[zero].ProductName
            };
            deliveryRoutes[zero] = new DeliveryRoute
            {
                TenantId = tenantId, RouteCode = $"{Prefix}-DR-{code}", RouteName = $"Retail Delivery Route {code}",
                CentreId = centres[zero].Id, ShiftType = ShiftType.Morning, IsActive = true
            };
            deliveryStops[zero] = new DeliveryRouteStop
            {
                TenantId = tenantId, DeliveryRouteId = deliveryRoutes[zero].Id, CustomerId = customers[zero].Id,
                AddressId = customerAddresses[zero].Id, Sequence = 1, PlannedQuantityLitres = 10m + zero % 15, IsActive = true
            };

            var species = zero % 2 == 0 ? AnimalSpecies.Cow : AnimalSpecies.Buffalo;
            breeds[zero] = new AnimalBreed
            {
                TenantId = tenantId, Species = species, BreedName = $"{Prefix} {species} Cross {code}",
                Code = $"{Prefix}-BR-{code}", IsActive = true, CreatedAtUtc = stamp, CreatedBy = ownerId
            };
            animals[zero] = new Animal
            {
                TenantId = tenantId, FarmerId = farmers[zero].Id, BreedId = breeds[zero].Id,
                AnimalTagNumber = $"{Prefix}-AN-{code}", NormalizedTagNumber = $"{Prefix}-AN-{code}",
                Species = species, Sex = AnimalSex.Female, DateOfBirth = today.AddYears(-3).AddDays(-zero % 200),
                IsDateOfBirthEstimated = true, AcquisitionDate = today.AddYears(-1), Status = AnimalStatus.Active,
                IsActive = true, Notes = "Synthetic demo animal", CreatedAtUtc = stamp, CreatedBy = ownerId
            };
            identifications[zero] = new AnimalIdentification
            {
                TenantId = tenantId, AnimalId = animals[zero].Id, Type = AnimalIdentificationType.EarTag,
                Value = $"{Prefix}-EAR-{code}", NormalizedValue = $"{Prefix}-EAR-{code}",
                Issuer = "Demo Dairy", IsPrimary = true, IssuedOn = today.AddDays(-180), CreatedAtUtc = stamp, CreatedBy = ownerId
            };
            careSchedules[zero] = new AnimalCareSchedule
            {
                TenantId = tenantId, AnimalId = animals[zero].Id, Type = AnimalCareScheduleType.Vaccination,
                CareName = "Routine FMD vaccination reminder", NextDueDate = today.AddDays(14 + zero % 30),
                ReminderLeadDays = 7, IsActive = true, CreatedBy = ownerId, CreatedAtUtc = stamp
            };
            healthRecords[zero] = new AnimalHealthRecord
            {
                TenantId = tenantId, AnimalId = animals[zero].Id, VisitDate = day,
                FarmerReportedSymptoms = "Routine wellness visit", ClinicalObservations = "No urgent concerns recorded",
                Status = AnimalHealthRecordStatus.Draft, Notes = "Synthetic draft record; veterinary review pending",
                CreatedBy = ownerId, CreatedAtUtc = stamp
            };

        }

        db.Farmers.AddRange(farmers);
        db.Collectors.AddRange(collectors);
        db.CollectionRoutes.AddRange(routes);
        db.Villages.AddRange(villages);
        db.RouteVillages.AddRange(routeVillages);
        db.CollectorRouteAssignments.AddRange(collectorAssignments);
        db.MilkCollections.AddRange(collections);
        db.MilkRateCharts.AddRange(charts);
        db.MilkRateChartDetails.AddRange(chartDetails);
        db.FarmerAdvances.AddRange(advances);
        db.InventoryCategories.AddRange(inventoryCategories);
        db.InventoryProducts.AddRange(inventoryProducts);
        db.InventoryProductUnits.AddRange(inventoryUnits);
        db.InventorySuppliers.AddRange(inventorySuppliers);
        db.InventoryPurchases.AddRange(purchases);
        db.InventoryPurchaseLines.AddRange(purchaseLines);
        db.MilkQualityStandards.AddRange(qualityStandards);
        db.MilkQualitySamples.AddRange(qualitySamples);
        db.ChillingCentres.AddRange(centres);
        db.MilkStorageTanks.AddRange(tanks);
        db.TankTemperatureReadings.AddRange(temperatureReadings);
        db.MilkReceipts.AddRange(receipts);
        db.MilkReceiptSources.AddRange(receiptSources);
        db.MilkBatches.AddRange(batches);
        db.MilkBatchSources.AddRange(batchSources);
        db.Workers.AddRange(workers);
        db.WorkShifts.AddRange(shifts);
        db.WorkerWorksiteAssignments.AddRange(worksiteAssignments);
        db.WorkerShiftAssignments.AddRange(shiftAssignments);
        db.WorkerShiftOccurrences.AddRange(occurrences);
        db.WorkerAttendances.AddRange(attendances);
        db.ExpenseCategories.AddRange(expenseCategories);
        db.ExpenseVehicles.AddRange(vehicles);
        db.DairyExpenses.AddRange(expenses);
        db.ExpenseAllocations.AddRange(expenseAllocations);
        db.DistributionCustomers.AddRange(customers);
        db.DistributionCustomerAddresses.AddRange(customerAddresses);
        db.MilkProducts.AddRange(milkProducts);
        db.CustomerSellingRates.AddRange(sellingRates);
        db.CustomerOrders.AddRange(orders);
        db.CustomerOrderItems.AddRange(orderItems);
        db.DeliveryRoutes.AddRange(deliveryRoutes);
        db.DeliveryRouteStops.AddRange(deliveryStops);
        db.AnimalBreeds.AddRange(breeds);
        db.Animals.AddRange(animals);
        db.AnimalIdentifications.AddRange(identifications);
        db.AnimalCareSchedules.AddRange(careSchedules);
        db.AnimalHealthRecords.AddRange(healthRecords);

        return RowCount * 48;
    }

    private static Guid StableGuid(string kind, int number)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{Prefix}:{kind}:{number:D4}"));
        return new Guid(bytes.AsSpan(0, 16));
    }
}
