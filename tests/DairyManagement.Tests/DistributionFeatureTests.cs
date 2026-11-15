using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace DairyManagement.Tests;

public sealed class DistributionFeatureTests
{
    [Fact]
    public async Task All_customer_types_are_supported_and_customer_codes_are_tenant_scoped()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var service = NewService(fixture);
        var types = new[] { DistributionCustomerType.Household, DistributionCustomerType.Shop,
            DistributionCustomerType.Hotel, DistributionCustomerType.Restaurant, DistributionCustomerType.Distributor };

        foreach (var type in types)
            await service.CreateCustomerAsync(Customer($"C-{type}", $"{type} customer", type), Ct);

        var duplicate = await Assert.ThrowsAsync<OperationalOperationException>(() =>
            service.CreateCustomerAsync(Customer("c-household", "Second household", DistributionCustomerType.Household), Ct));
        Assert.True(duplicate.IsConflict);

        var otherTenant = new Tenant { DairyName = "Other Dairy", TenantCode = "OTHER-01", OwnerName = "Other Owner", MobileNumber = "9000000099" };
        fixture.Db.Tenants.Add(otherTenant);
        await fixture.Db.SaveChangesAsync(Ct);
        var otherOwner = await fixture.CreateUserAsync("other-owner@example.test", DairyRoles.Owner, otherTenant.Id);
        fixture.TenantContext.TenantId = otherTenant.Id;
        fixture.TenantContext.UserId = otherOwner.Id;
        var otherTenantCustomer = await service.CreateCustomerAsync(Customer("C-Household", "Different dairy customer", DistributionCustomerType.Household), Ct);

        Assert.Equal("C-HOUSEHOLD", otherTenantCustomer.CustomerCode);
        Assert.Single(await service.SearchCustomersAsync(null, 1, 100, Ct));
    }

    [Fact]
    public async Task Order_snapshots_customer_rate_and_recurring_generation_is_idempotent()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var service = NewService(fixture);
        var customer = await service.CreateCustomerAsync(Customer("ORD-01", "Rate Customer", DistributionCustomerType.Shop), Ct);
        var address = await service.AddAddressAsync(new(customer.Id, "Shop", "Main Road", "Karnal", null, "Haryana", "132001", null, null, true), Ct);
        var product = await service.CreateProductAsync(new("COW-01", "Cow milk", MilkType.Cow, "Litre", false, true), Ct);
        var start = new DateOnly(2026, 1, 1);
        var deliveryDate = new DateOnly(2026, 11, 20);
        var tenantId = fixture.Tenant.Id;
        var defaultRate = new CustomerSellingRate { TenantId = tenantId, ProductId = product.Id, RatePerLitre = 42m,
            EffectiveFrom = start, Status = SellingRateStatus.Approved, CreatedBy = "rate-maker", ApprovedBy = "rate-approver" };
        var specificRate = new CustomerSellingRate { TenantId = tenantId, CustomerId = customer.Id, ProductId = product.Id,
            RatePerLitre = 47.25m, EffectiveFrom = start, Status = SellingRateStatus.Approved, CreatedBy = "rate-maker", ApprovedBy = "rate-approver" };
        fixture.Db.CustomerSellingRates.AddRange(defaultRate, specificRate);
        await fixture.Db.SaveChangesAsync(Ct);

        var idempotencyKey = Guid.NewGuid();
        var orderRequest = new CustomerOrderRequest(customer.Id, address.Id, deliveryDate, ShiftType.Morning, idempotencyKey,
            "test order", [new CustomerOrderLineRequest(product.Id, 12m)]);
        var order = await service.CreateOrderAsync(orderRequest, Ct);
        var replay = await service.CreateOrderAsync(orderRequest, Ct);
        var line = await fixture.Db.CustomerOrderItems.SingleAsync(x => x.TenantId == tenantId && x.CustomerOrderId == order.Id, Ct);

        Assert.Equal(order.Id, replay.Id);
        Assert.Equal(47.25m, line.RateSnapshot);
        Assert.Equal(specificRate.Id, line.SellingRateId);
        Assert.Equal(42m, defaultRate.RatePerLitre);

        var scheduleId = await service.CreateRecurringOrderAsync(new("DAILY-01", customer.Id, address.Id,
            RecurringOrderFrequency.Daily, 127, ShiftType.Morning, deliveryDate, null,
            [new CustomerOrderLineRequest(product.Id, 2m)]), Ct);
        Assert.NotEqual(Guid.Empty, scheduleId);
        Assert.Equal(1, await service.GenerateRecurringOrdersAsync(deliveryDate, Ct));
        Assert.Equal(0, await service.GenerateRecurringOrdersAsync(deliveryDate, Ct));
        Assert.Single(await fixture.Db.RecurringOrderGenerations.Where(x => x.TenantId == tenantId && x.RecurringCustomerOrderId == scheduleId).ToListAsync(Ct));
    }

    [Fact]
    public async Task Credit_limit_blocks_confirmation_until_owner_records_override()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var service = NewService(fixture);
        var customer = await service.CreateCustomerAsync(Customer("CREDIT-01", "Credit Customer", DistributionCustomerType.Hotel) with { CreditLimit = 10m }, Ct);
        var address = await service.AddAddressAsync(new(customer.Id, "Hotel", "Hotel Road", "Karnal", null, "Haryana", "132001", null, null, true), Ct);
        var product = await service.CreateProductAsync(new("BUFF-01", "Buffalo milk", MilkType.Buffalo, "Litre", false, true), Ct);
        fixture.Db.CustomerSellingRates.Add(new CustomerSellingRate { TenantId = fixture.Tenant.Id, ProductId = product.Id,
            RatePerLitre = 5m, EffectiveFrom = new DateOnly(2020, 1, 1), Status = SellingRateStatus.Approved,
            CreatedBy = "rate-maker", ApprovedBy = "rate-approver" });
        await fixture.Db.SaveChangesAsync(Ct);
        var deliveryDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var order = await service.CreateOrderAsync(new(customer.Id, address.Id, deliveryDate, ShiftType.Morning,
            Guid.NewGuid(), null, [new CustomerOrderLineRequest(product.Id, 20m)]), Ct);

        var rejected = await Assert.ThrowsAsync<OperationalOperationException>(() => service.ConfirmOrderAsync(order.Id, null, Ct));
        Assert.Contains("Credit limit", rejected.Message, StringComparison.OrdinalIgnoreCase);
        await service.OverrideCreditAsync(new(customer.Id, order.Id, "Owner approved this order."), Ct);
        var confirmed = await service.ConfirmOrderAsync(order.Id, null, Ct);

        Assert.Equal(CustomerOrderStatus.Confirmed, confirmed.Status);
        Assert.Contains(fixture.Db.CustomerCreditOverrides, x => x.TenantId == fixture.Tenant.Id && x.CustomerOrderId == order.Id
            && x.CreditLimitSnapshot == 10m && x.RequestedExposureSnapshot == 100m);
    }

    [Fact]
    public async Task Distribution_report_details_load_every_report_section_for_empty_period()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.IsOwner = true;
        var service = NewService(fixture);
        var centre = new ChillingCentre { TenantId = fixture.Tenant.Id, CentreCode = "REPORT-01",
            CentreName = "Report Centre", CreatedBy = fixture.TenantContext.UserId! };
        fixture.Db.ChillingCentres.Add(centre);
        await fixture.Db.SaveChangesAsync(Ct);

        var summary = await service.GetReportSummaryAsync(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 7), centre.Id, Ct);
        var report = await service.GetReportDetailsAsync(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 7), centre.Id, Ct);

        Assert.Equal(0m, summary.SalesAmount);
        Assert.Equal(0m, summary.ReceiptsAmount);
        Assert.Equal(new DateOnly(2026, 11, 1), report.From);
        Assert.Equal(new DateOnly(2026, 11, 7), report.To);
        Assert.Empty(report.DailyDispatches);
        Assert.Empty(report.RouteDeliveries);
        Assert.Empty(report.CustomerSales);
        Assert.Empty(report.ProductSales);
        Assert.Empty(report.Returns);
        Assert.Empty(report.Wastage);
        Assert.Empty(report.PaymentCollections);
        Assert.Empty(report.CentreDispatches);
        Assert.Empty(report.VehicleDispatches);
        Assert.Empty(report.OutstandingCustomers);
        Assert.Empty(report.OverdueInvoices);
        Assert.Contains("Gross margin is not shown", report.GrossMarginNote, StringComparison.Ordinal);
    }

    [Fact]
    public void Sql_server_model_has_tenant_composite_keys_and_concurrency_tokens_for_distribution()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=DistributionModelOnly;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        using var db = new ApplicationDbContext(options);
        var customer = Assert.IsAssignableFrom<IReadOnlyEntityType>(db.Model.FindEntityType(typeof(DistributionCustomer)));
        var customerKey = customer.GetKeys().Single(x => x.Properties.Select(p => p.Name).SequenceEqual(["Id", "TenantId"]));
        Assert.False(customerKey.IsPrimaryKey());
        Assert.True(customer.FindProperty(nameof(DistributionCustomer.RowVersion))!.IsConcurrencyToken);

        var reservation = db.Model.FindEntityType(typeof(DistributionStockReservation));
        Assert.NotNull(reservation);
        Assert.True(reservation.FindProperty(nameof(DistributionStockReservation.RowVersion))!.IsConcurrencyToken);
        var script = db.Database.GenerateCreateScript();
        Assert.Contains("CREATE TABLE [DistributionCustomers]", script);
        Assert.Contains("CREATE TABLE [CustomerReceivableLedger]", script);
        Assert.Contains("CREATE TABLE [DistributionStockReservations]", script);
        Assert.Contains("CREATE TABLE [DeliveryProofs]", script);
    }

    private static DistributionCustomerRequest Customer(string code, string name, DistributionCustomerType type) =>
        new(code, name, type, null, null, null, null, 0, 0, true);

    private static DistributionService NewService(IdentityFixture fixture) => new(fixture.Db, fixture.TenantContext,
        new TenantMilkCollectionPermissionService(fixture.Db, fixture.TenantContext), new InMemoryDistributionArtifactStorage());

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class InMemoryDistributionArtifactStorage : IDistributionArtifactStorage
    {
        private readonly Dictionary<string, byte[]> _items = [];
        public Task<string> StoreAsync(Guid tenantId, Guid artifactId, byte[] content, CancellationToken cancellationToken)
        { var key = $"{tenantId:N}/{artifactId:N}.dat"; _items[key] = content.ToArray(); return Task.FromResult(key); }
        public Task<byte[]?> ReadAsync(string storageKey, CancellationToken cancellationToken)
            => Task.FromResult(_items.TryGetValue(storageKey, out var content) ? content.ToArray() : null);
        public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
        { _items.Remove(storageKey); return Task.CompletedTask; }
    }
}
