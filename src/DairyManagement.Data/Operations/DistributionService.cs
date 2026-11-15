using System.Data;
using System.Security.Cryptography;
using System.Text;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class DistributionService(ApplicationDbContext db, ITenantContext tenantContext,
    ITenantMilkCollectionPermissionService permissions, IDistributionArtifactStorage artifactStorage,
    ISecurityComplianceService? securityCompliance = null)
    : TenantOperationsServiceBase(db, tenantContext, securityCompliance), IDistributionService
{
    private ITenantMilkCollectionPermissionService Permissions { get; } = permissions;
    private IDistributionArtifactStorage ArtifactStorage { get; } = artifactStorage;
    private static decimal RoundMoney(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string Normalize(string value, int max, string label)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new OperationalOperationException($"{label} is required.");
        var normalized = value.Trim();
        if (normalized.Length > max) throw new OperationalOperationException($"{label} cannot exceed {max} characters.");
        return normalized;
    }

    private async Task RequirePermissionAsync(TenantMilkCollectionPermission permission, CancellationToken ct)
    {
        _ = RequireTenantId(); _ = RequireUserId();
        if (TenantContext.IsOwner) return;
        if (!await Permissions.HasAsync(permission, ct)) throw new UnauthorizedAccessException($"The {permission} permission is required.");
    }

    private async Task EnsureCentreScopeAsync(Guid centreId, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        if (!await Db.ChillingCentres.AnyAsync(x => x.TenantId == tenant && x.Id == centreId && x.IsActive, ct))
            throw new OperationalOperationException("The active chilling centre was not found in this dairy.");
        if (TenantContext.IsOwner || TenantContext.IsManager) return;
        var user = RequireUserId();
        if (!await Db.ChillingCentreUserAssignments.AnyAsync(x => x.TenantId == tenant && x.ChillingCentreId == centreId
                && x.UserId == user && x.IsActive && x.RevokedAtUtc == null, ct))
            throw new UnauthorizedAccessException("You are not assigned to this chilling centre.");
    }

    private async Task EnsureRouteScopeAsync(Guid routeId, DateOnly date, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        if (!await Db.DeliveryRoutes.AnyAsync(x => x.TenantId == tenant && x.Id == routeId && x.IsActive, ct))
            throw new OperationalOperationException("The active delivery route was not found in this dairy.");
        if (TenantContext.IsOwner || TenantContext.IsManager) return;
        var user = RequireUserId();
        var driver = await Db.Workers.Where(x => x.TenantId == tenant && x.ApplicationUserId == user && x.WorkerType == WorkerType.Driver
                && x.EmploymentStatus == WorkerEmploymentStatus.Active).Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
        if (!driver.HasValue || !await Db.DeliveryRouteAssignments.AnyAsync(x => x.TenantId == tenant
                && x.DeliveryRouteId == routeId && x.DriverWorkerId == driver.Value && x.BusinessDate == date && x.IsActive, ct))
            throw new UnauthorizedAccessException("You are not assigned to this delivery route and date.");
    }

    private async Task<TimeZoneInfo> GetZoneAsync(Guid tenant, CancellationToken ct)
    {
        var zoneId = await Db.TenantDistributionSettings.AsNoTracking().Where(x => x.TenantId == tenant)
            .Select(x => x.TimeZoneId).SingleOrDefaultAsync(ct) ?? "Asia/Kolkata";
        try { return TimeZoneInfo.FindSystemTimeZoneById(zoneId); }
        catch (TimeZoneNotFoundException) { throw new OperationalOperationException("Configure a valid tenant time zone before recording business dates."); }
    }

    private async Task<CustomerSellingRate?> ResolveRateAsync(Guid tenant, Guid customerId, Guid productId, DateOnly date, CancellationToken ct)
    {
        var query = Db.CustomerSellingRates.AsNoTracking().Where(x => x.TenantId == tenant && x.ProductId == productId
            && x.Status == SellingRateStatus.Approved && x.EffectiveFrom <= date && (!x.EffectiveTo.HasValue || x.EffectiveTo > date));
        return await query.Where(x => x.CustomerId == customerId).OrderByDescending(x => x.EffectiveFrom).FirstOrDefaultAsync(ct)
            ?? await query.Where(x => x.CustomerId == null).OrderByDescending(x => x.EffectiveFrom).FirstOrDefaultAsync(ct);
    }

    private async Task<DistributionCustomer> CustomerAsync(Guid tenant, Guid id, CancellationToken ct) =>
        await Db.DistributionCustomers.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id && x.IsActive, ct)
        ?? throw new OperationalOperationException("The active customer was not found in this dairy.");

    private async Task<(decimal NetReceivable, decimal Committed)> ExposureComponentsAsync(Guid tenant, Guid customerId, CancellationToken ct)
    {
        var net = await Db.CustomerReceivableLedger.Where(x => x.TenantId == tenant && x.CustomerId == customerId)
            .SumAsync(x => (decimal?)(x.DebitAmount - x.CreditAmount), ct) ?? 0m;
        var orderItems = await (from item in Db.CustomerOrderItems.AsNoTracking()
            join order in Db.CustomerOrders.AsNoTracking() on new { Id = item.CustomerOrderId, item.TenantId } equals new { Id = order.Id, order.TenantId }
            where item.TenantId == tenant && order.CustomerId == customerId
                && order.Status != CustomerOrderStatus.Cancelled && order.Status != CustomerOrderStatus.Draft
            select new { item, order.Status }).ToListAsync(ct);
        var committed = 0m;
        foreach (var item in orderItems)
        {
            var openQty = Math.Max(0m, item.item.OrderedQuantityLitres - item.item.DeliveredQuantityLitres - item.item.ReturnedQuantityLitres);
            committed += RoundMoney(openQty * item.item.RateSnapshot);
        }
        var billedIds = Db.CustomerInvoiceItems.AsNoTracking().Where(x => x.TenantId == tenant)
            .Select(x => x.DeliveryConfirmationItemId);
        var unbilled = await (from line in Db.DeliveryConfirmationItems.AsNoTracking()
            join dispatchItem in Db.DistributionDispatchItems.AsNoTracking() on new { Id = line.DispatchItemId, line.TenantId } equals new { Id = dispatchItem.Id, dispatchItem.TenantId }
            join orderItem in Db.CustomerOrderItems.AsNoTracking() on new { Id = dispatchItem.CustomerOrderItemId, dispatchItem.TenantId } equals new { Id = orderItem.Id, orderItem.TenantId }
            join order in Db.CustomerOrders.AsNoTracking() on new { Id = orderItem.CustomerOrderId, orderItem.TenantId } equals new { Id = order.Id, order.TenantId }
            where line.TenantId == tenant && order.CustomerId == customerId && !billedIds.Contains(line.Id)
            select (decimal?)(line.DeliveredQuantityLitres * orderItem.RateSnapshot)).SumAsync(ct) ?? 0m;
        return (net, committed + RoundMoney(unbilled));
    }

    private async Task<DistributionCustomerSummary> CustomerSummaryAsync(DistributionCustomer customer, CancellationToken ct)
    {
        var (net, committed) = await ExposureComponentsAsync(customer.TenantId, customer.Id, ct);
        return new(customer.Id, customer.CustomerCode, customer.CustomerName, customer.CustomerType, customer.MobileNumber,
            customer.CreditLimit, Math.Max(0m, net), customer.IsActive, customer.IsCreditSuspended);
    }

    private static CustomerOrderSummary OrderSummary(CustomerOrder order, string customer, IEnumerable<CustomerOrderItem> items) =>
        new(order.Id, order.OrderNumber, customer, order.DeliveryDate, order.ShiftType, order.Status, items.Sum(x => x.OrderedQuantityLitres));

    public async Task<IReadOnlyList<DistributionCustomerSummary>> SearchCustomersAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionView, ct);
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = Db.DistributionCustomers.AsNoTracking().Where(x => x.TenantId == tenant);
        if (!string.IsNullOrWhiteSpace(search)) { var q = search.Trim(); query = query.Where(x => x.CustomerName.Contains(q) || x.CustomerCode.Contains(q) || (x.MobileNumber != null && x.MobileNumber.Contains(q))); }
        var rows = await query.OrderBy(x => x.CustomerName).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var result = new List<DistributionCustomerSummary>(rows.Count); foreach (var row in rows) result.Add(await CustomerSummaryAsync(row, ct)); return result;
    }

    public async Task<DistributionCustomerSummary> CreateCustomerAsync(DistributionCustomerRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = RequireTenantId(); var actor = RequireUserId();
        await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionManageCustomers, ct);
        if (!Enum.IsDefined(request.CustomerType) || request.CreditLimit < 0 || request.PaymentTermsDays < 0 || request.PaymentTermsDays > 365)
            throw new OperationalOperationException("Customer type, credit limit, or payment terms are invalid.");
        var code = Normalize(request.CustomerCode, 32, "Customer code").ToUpperInvariant(); var name = Normalize(request.CustomerName, 160, "Customer name");
        var mobile = CleanOptional(request.MobileNumber); var normalizedMobile = mobile is null ? null : new string(mobile.Where(char.IsDigit).ToArray());
        if (normalizedMobile is { Length: 0 }) normalizedMobile = null;
        if (await Db.DistributionCustomers.AnyAsync(x => x.TenantId == tenant && x.CustomerCode == code, ct))
            throw new OperationalOperationException("That customer code already exists in this dairy.", isConflict: true);
        if (normalizedMobile is not null && await Db.DistributionCustomers.AnyAsync(x => x.TenantId == tenant
                && x.NormalizedMobileNumber == normalizedMobile && x.CustomerName.ToUpper() == name.ToUpper(), ct))
            throw new OperationalOperationException("A customer with the same normalized name and phone already exists. Review the existing record before adding another.", isConflict: true);
        var customer = new DistributionCustomer { TenantId = tenant, CustomerCode = code, CustomerName = name,
            CustomerType = request.CustomerType, MobileNumber = mobile, NormalizedMobileNumber = normalizedMobile,
            Email = CleanOptional(request.Email), BillingAddress = CleanOptional(request.BillingAddress),
            TaxRegistrationNumber = CleanOptional(request.TaxRegistrationNumber), CreditLimit = request.CreditLimit,
            PaymentTermsDays = request.PaymentTermsDays, IsActive = request.IsActive, CreatedBy = actor };
        Db.DistributionCustomers.Add(customer); AddAudit(tenant, nameof(DistributionCustomer), customer.Id, "CustomerCreated", actor, $"{code}; {name}; {request.CustomerType}.");
        await Db.SaveChangesAsync(ct); return await CustomerSummaryAsync(customer, ct);
    }

    public async Task<IReadOnlyList<DistributionCustomerAddress>> GetAddressesAsync(Guid customerId, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionView, ct);
        _ = await CustomerAsync(tenant, customerId, ct);
        return await Db.DistributionCustomerAddresses.AsNoTracking().Where(x => x.TenantId == tenant && x.CustomerId == customerId && x.IsActive).OrderByDescending(x => x.IsDefault).ThenBy(x => x.Label).ToListAsync(ct);
    }

    public async Task<DistributionCustomerAddress> AddAddressAsync(DistributionCustomerAddressRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = RequireTenantId(); var actor = RequireUserId();
        await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionManageCustomers, ct);
        _ = await CustomerAsync(tenant, request.CustomerId, ct);
        if ((request.Latitude.HasValue != request.Longitude.HasValue) || (request.Latitude is < -90 or > 90) || (request.Longitude is < -180 or > 180))
            throw new OperationalOperationException("Enter both valid latitude and longitude values, or leave both blank.");
        if (request.IsDefault)
            foreach (var old in await Db.DistributionCustomerAddresses.Where(x => x.TenantId == tenant && x.CustomerId == request.CustomerId && x.IsDefault).ToListAsync(ct)) old.IsDefault = false;
        var row = new DistributionCustomerAddress { TenantId = tenant, CustomerId = request.CustomerId,
            Label = Normalize(request.Label, 60, "Address label"), AddressLine = Normalize(request.AddressLine, 800, "Address"),
            City = CleanOptional(request.City), District = CleanOptional(request.District), State = CleanOptional(request.State),
            PostalCode = CleanOptional(request.PostalCode), Latitude = request.Latitude, Longitude = request.Longitude,
            IsDefault = request.IsDefault, IsActive = true };
        Db.DistributionCustomerAddresses.Add(row); AddAudit(tenant, nameof(DistributionCustomerAddress), row.Id, "AddressAdded", actor, $"Customer {request.CustomerId}; {row.Label}.");
        await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<IReadOnlyList<MilkProduct>> SearchProductsAsync(string? search, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionView, ct);
        var query = Db.MilkProducts.AsNoTracking().Where(x => x.TenantId == tenant && x.IsActive);
        if (!string.IsNullOrWhiteSpace(search)) { var q = search.Trim(); query = query.Where(x => x.ProductCode.Contains(q) || x.ProductName.Contains(q)); }
        return await query.OrderBy(x => x.ProductName).Take(200).ToListAsync(ct);
    }

    public async Task<MilkProduct> CreateProductAsync(MilkProductRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = RequireTenantId(); var actor = RequireUserId();
        await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionManageCustomers, ct);
        if (request.MilkType.HasValue && !Enum.IsDefined(request.MilkType.Value)) throw new OperationalOperationException("Choose a supported milk type.");
        if (request.MilkType.HasValue && request.RequiresMixedBatch) throw new OperationalOperationException("A product cannot require both a pure type and mixed milk.");
        var code = Normalize(request.ProductCode, 32, "Product code").ToUpperInvariant();
        if (await Db.MilkProducts.AnyAsync(x => x.TenantId == tenant && x.ProductCode == code, ct)) throw new OperationalOperationException("That product code already exists.", isConflict: true);
        var product = new MilkProduct { TenantId = tenant, ProductCode = code, ProductName = Normalize(request.ProductName, 160, "Product name"),
            MilkType = request.MilkType, UnitOfMeasure = Normalize(request.UnitOfMeasure, 24, "Unit"), RequiresMixedBatch = request.RequiresMixedBatch,
            IsActive = request.IsActive, CreatedBy = actor };
        Db.MilkProducts.Add(product); AddAudit(tenant, nameof(MilkProduct), product.Id, "ProductCreated", actor, $"{code}; {product.ProductName}.");
        await Db.SaveChangesAsync(ct); return product;
    }

    public async Task<CustomerSellingRate> CreateRateDraftAsync(CustomerSellingRateRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = RequireTenantId(); var actor = RequireUserId();
        await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionManageRates, ct);
        if (request.RatePerLitre <= 0 || (request.EffectiveTo.HasValue && request.EffectiveTo <= request.EffectiveFrom)) throw new OperationalOperationException("Enter a positive rate and a valid effective date range.");
        if (request.CustomerId.HasValue) _ = await CustomerAsync(tenant, request.CustomerId.Value, ct);
        var product = await Db.MilkProducts.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.ProductId && x.IsActive, ct) ?? throw new OperationalOperationException("Active product not found.");
        var row = new CustomerSellingRate { TenantId = tenant, CustomerId = request.CustomerId, ProductId = product.Id,
            RatePerLitre = request.RatePerLitre, EffectiveFrom = request.EffectiveFrom, EffectiveTo = request.EffectiveTo,
            Status = SellingRateStatus.PendingApproval, CreatedBy = actor, ApprovalReason = CleanOptional(request.Reason) };
        Db.CustomerSellingRates.Add(row); Db.SellingRateApprovalHistories.Add(new SellingRateApprovalHistory { TenantId = tenant, CustomerSellingRateId = row.Id,
            Status = SellingRateStatus.PendingApproval, ActorId = actor, Reason = CleanOptional(request.Reason) ?? "Rate submitted for approval." });
        AddAudit(tenant, nameof(CustomerSellingRate), row.Id, "RateSubmitted", actor, $"product={product.ProductCode}; customer={request.CustomerId}; rate={row.RatePerLitre:0.0000}; from={row.EffectiveFrom}.");
        await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<CustomerSellingRate> ApproveRateAsync(Guid id, string reason, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionManageRates, ct);
        var row = await Db.CustomerSellingRates.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct) ?? throw new OperationalOperationException("Selling rate not found.");
        if (row.Status != SellingRateStatus.PendingApproval) throw new OperationalOperationException("Only a pending rate can be approved.", isConflict: true);
        if (row.CreatedBy == actor) throw new UnauthorizedAccessException("A user cannot approve their own selling rate.");
        var end = row.EffectiveTo ?? DateOnly.MaxValue;
        var overlaps = await Db.CustomerSellingRates.AnyAsync(x => x.TenantId == tenant && x.Id != row.Id && x.ProductId == row.ProductId
            && x.CustomerId == row.CustomerId && x.Status == SellingRateStatus.Approved && x.EffectiveFrom < end
            && (!x.EffectiveTo.HasValue || x.EffectiveTo > row.EffectiveFrom), ct);
        if (overlaps) throw new OperationalOperationException("The approved rate period overlaps another approved rate for the same product and customer.", isConflict: true);
        row.Status = SellingRateStatus.Approved; row.ApprovedBy = actor; row.ApprovedAtUtc = DateTimeOffset.UtcNow; row.ApprovalReason = Normalize(reason, 500, "Approval reason");
        Db.SellingRateApprovalHistories.Add(new SellingRateApprovalHistory { TenantId = tenant, CustomerSellingRateId = row.Id,
            Status = row.Status, ActorId = actor, Reason = row.ApprovalReason });
        AddAudit(tenant, nameof(CustomerSellingRate), row.Id, "RateApproved", actor, row.ApprovalReason); await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<DistributionTaxRule> CreateTaxRuleDraftAsync(DistributionTaxRuleRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionManageRates, ct);
        if (request.EffectiveTo.HasValue && request.EffectiveTo <= request.EffectiveFrom) throw new OperationalOperationException("Tax effective date range is invalid.");
        if (!request.IsTaxExempt && (request.Components is null || request.Components.Count == 0 || request.Components.Any(x => x.RatePercent < 0 || x.RatePercent > 100)))
            throw new OperationalOperationException("Add one or more verified tax components, or explicitly mark the rule tax exempt.");
        if (request.IsTaxExempt && request.Components.Count != 0) throw new OperationalOperationException("Tax-exempt rules cannot include tax components.");
        if (!await Db.MilkProducts.AnyAsync(x => x.TenantId == tenant && x.Id == request.ProductId && x.IsActive, ct)) throw new OperationalOperationException("Active product not found.");
        var row = new DistributionTaxRule { TenantId = tenant, ProductId = request.ProductId, TaxCode = Normalize(request.TaxCode, 40, "Tax code"),
            IsTaxExempt = request.IsTaxExempt, EffectiveFrom = request.EffectiveFrom, EffectiveTo = request.EffectiveTo, CreatedBy = actor, Status = DistributionTaxRuleStatus.Draft };
        Db.DistributionTaxRules.Add(row); foreach (var c in request.Components) Db.DistributionTaxRuleComponents.Add(new DistributionTaxRuleComponent { TenantId = tenant,
            DistributionTaxRuleId = row.Id, ComponentCode = Normalize(c.ComponentCode, 32, "Tax component code"), RatePercent = c.RatePercent, SortOrder = c.SortOrder });
        AddAudit(tenant, nameof(DistributionTaxRule), row.Id, "TaxRuleDraftCreated", actor, row.TaxCode); await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<DistributionTaxRule> ApproveTaxRuleAsync(Guid id, string reason, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionManageRates, ct);
        var row = await Db.DistributionTaxRules.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct) ?? throw new OperationalOperationException("Tax rule not found.");
        if (row.Status != DistributionTaxRuleStatus.Draft) throw new OperationalOperationException("Only a draft tax rule can be approved.");
        if (row.CreatedBy == actor) throw new UnauthorizedAccessException("A user cannot approve their own tax rule.");
        var end = row.EffectiveTo ?? DateOnly.MaxValue;
        if (await Db.DistributionTaxRules.AnyAsync(x => x.TenantId == tenant && x.Id != row.Id && x.ProductId == row.ProductId && x.Status == DistributionTaxRuleStatus.Approved
            && x.EffectiveFrom < end && (!x.EffectiveTo.HasValue || x.EffectiveTo > row.EffectiveFrom), ct)) throw new OperationalOperationException("Tax rule effective period overlaps an approved rule.");
        row.Status = DistributionTaxRuleStatus.Approved; row.ApprovedBy = actor; row.ApprovedAtUtc = DateTimeOffset.UtcNow;
        AddAudit(tenant, nameof(DistributionTaxRule), row.Id, "TaxRuleApproved", actor, Normalize(reason, 500, "Approval reason")); await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<CustomerOrderSummary> CreateOrderAsync(CustomerOrderRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionManageOrders, ct);
        if (request.IdempotencyKey == Guid.Empty || request.Items is null || request.Items.Count == 0) throw new OperationalOperationException("Add order items and an idempotency key.");
        var existing = await Db.CustomerOrders.SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct);
        if (existing is not null) return await GetOrderSummaryAsync(existing, ct);
        var customer = await CustomerAsync(tenant, request.CustomerId, ct);
        var address = await Db.DistributionCustomerAddresses.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.AddressId && x.CustomerId == customer.Id && x.IsActive, ct)
            ?? throw new OperationalOperationException("Choose an active delivery address for this customer.");
        var productIds = request.Items.Select(x => x.ProductId).Distinct().ToArray();
        if (productIds.Length != request.Items.Count || request.Items.Any(x => x.QuantityLitres <= 0)) throw new OperationalOperationException("Each product can appear once and every quantity must be positive.");
        var products = await Db.MilkProducts.Where(x => x.TenantId == tenant && x.IsActive && productIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        if (products.Count != productIds.Length) throw new OperationalOperationException("An order product is inactive or belongs to another dairy.");
        var zone = await GetZoneAsync(tenant, ct); var businessDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        var row = new CustomerOrder { TenantId = tenant, OrderNumber = $"ORD-{DateTimeOffset.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..24].ToUpperInvariant(),
            CustomerId = customer.Id, DeliveryAddressId = address.Id, DeliveryDate = request.DeliveryDate, ShiftType = request.ShiftType,
            CustomerNameSnapshot = customer.CustomerName, AddressSnapshot = address.AddressLine, IdempotencyKey = request.IdempotencyKey,
            Notes = CleanOptional(request.Notes), CreatedBy = actor };
        Db.CustomerOrders.Add(row);
        foreach (var item in request.Items)
        {
            var rate = await ResolveRateAsync(tenant, customer.Id, item.ProductId, request.DeliveryDate, ct);
            Db.CustomerOrderItems.Add(new CustomerOrderItem { TenantId = tenant, CustomerOrderId = row.Id, ProductId = item.ProductId,
                OrderedQuantityLitres = item.QuantityLitres, RateSnapshot = rate?.RatePerLitre ?? 0m, SellingRateId = rate?.Id,
                ProductNameSnapshot = products[item.ProductId].ProductName });
        }
        AddAudit(tenant, nameof(CustomerOrder), row.Id, "OrderDraftCreated", actor, $"customer={customer.CustomerCode}; date={request.DeliveryDate}; shift={request.ShiftType}.");
        await Db.SaveChangesAsync(ct); return OrderSummary(row, customer.CustomerName, await Db.CustomerOrderItems.Where(x => x.TenantId == tenant && x.CustomerOrderId == row.Id).ToListAsync(ct));
    }

    private async Task<CustomerOrderSummary> GetOrderSummaryAsync(CustomerOrder row, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var name = await Db.DistributionCustomers.Where(x => x.TenantId == tenant && x.Id == row.CustomerId).Select(x => x.CustomerName).SingleAsync(ct);
        var items = await Db.CustomerOrderItems.Where(x => x.TenantId == tenant && x.CustomerOrderId == row.Id).ToListAsync(ct); return OrderSummary(row, name, items);
    }

    public async Task<CustomerOrderSummary> ConfirmOrderAsync(Guid id, string? expectedVersion, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionManageOrders, ct);
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var order = await Db.CustomerOrders.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct) ?? throw new OperationalOperationException("Order not found.");
        CheckVersion(expectedVersion, order.RowVersion); if (order.Status != CustomerOrderStatus.Draft) throw new OperationalOperationException("Only a draft order can be confirmed.");
        var customer = await CustomerAsync(tenant, order.CustomerId, ct); if (customer.IsCreditSuspended) throw new OperationalOperationException("This customer is suspended from credit orders.");
        var items = await Db.CustomerOrderItems.Where(x => x.TenantId == tenant && x.CustomerOrderId == id).ToListAsync(ct);
        foreach (var item in items)
        {
            var rate = await ResolveRateAsync(tenant, customer.Id, item.ProductId, order.DeliveryDate, ct) ?? throw new OperationalOperationException($"No approved selling rate exists for product {item.ProductNameSnapshot} on {order.DeliveryDate}.");
            item.RateSnapshot = rate.RatePerLitre; item.SellingRateId = rate.Id;
        }
        var (net, committed) = await ExposureComponentsAsync(tenant, customer.Id, ct); var requestExposure = items.Sum(x => RoundMoney(x.RateSnapshot * x.OrderedQuantityLitres));
        var overrideExists = await Db.CustomerCreditOverrides.AnyAsync(x => x.TenantId == tenant && x.CustomerOrderId == order.Id, ct);
        if (net + committed + requestExposure > customer.CreditLimit && !overrideExists)
            throw new OperationalOperationException($"Credit limit would be exceeded. Exposure after order: {RoundMoney(net + committed + requestExposure):0.00}; limit: {customer.CreditLimit:0.00}. Owner or authorized Manager approval is required.");
        order.Status = CustomerOrderStatus.Confirmed; order.ConfirmedBy = actor; order.ConfirmedAtUtc = DateTimeOffset.UtcNow;
        AddAudit(tenant, nameof(CustomerOrder), order.Id, "OrderConfirmed", actor, $"Credit exposure before order={RoundMoney(net + committed):0.00}; requested={requestExposure:0.00}.");
        await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return OrderSummary(order, customer.CustomerName, items);
    }

    public async Task<CustomerOrderSummary> CancelOrderAsync(Guid id, string reason, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionManageOrders, ct);
        var order = await Db.CustomerOrders.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct) ?? throw new OperationalOperationException("Order not found.");
        if (order.Status is not (CustomerOrderStatus.Draft or CustomerOrderStatus.Confirmed)) throw new OperationalOperationException("An order cannot be cancelled after dispatch begins.");
        order.Status = CustomerOrderStatus.Cancelled; order.CancellationReason = Normalize(reason, 500, "Cancellation reason");
        AddAudit(tenant, nameof(CustomerOrder), id, "OrderCancelled", actor, order.CancellationReason); await Db.SaveChangesAsync(ct); return await GetOrderSummaryAsync(order, ct);
    }

    public async Task<Guid> CreateRecurringOrderAsync(RecurringOrderRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionManageOrders, ct);
        if (request.EndDate.HasValue && request.EndDate < request.StartDate) throw new OperationalOperationException("Schedule end date must be after start date.");
        if (request.Frequency == RecurringOrderFrequency.SelectedDays && request.DaysOfWeekMask is <= 0 or > 127) throw new OperationalOperationException("Select at least one valid weekday.");
        var customer = await CustomerAsync(tenant, request.CustomerId, ct);
        if (!await Db.DistributionCustomerAddresses.AnyAsync(x => x.TenantId == tenant && x.Id == request.AddressId && x.CustomerId == customer.Id && x.IsActive, ct)) throw new OperationalOperationException("Active customer address not found.");
        if (request.Items.Count == 0 || request.Items.Any(x => x.QuantityLitres <= 0) || request.Items.Select(x => x.ProductId).Distinct().Count() != request.Items.Count) throw new OperationalOperationException("Add unique products with positive quantities.");
        var row = new RecurringCustomerOrder { TenantId = tenant, ScheduleCode = Normalize(request.ScheduleCode, 32, "Schedule code").ToUpperInvariant(), CustomerId = customer.Id,
            DeliveryAddressId = request.AddressId, Frequency = request.Frequency, DaysOfWeekMask = request.DaysOfWeekMask, ShiftType = request.ShiftType,
            StartDate = request.StartDate, EndDate = request.EndDate, CreatedBy = actor };
        if (await Db.RecurringCustomerOrders.AnyAsync(x => x.TenantId == tenant && x.ScheduleCode == row.ScheduleCode, ct)) throw new OperationalOperationException("Schedule code already exists.", isConflict: true);
        Db.RecurringCustomerOrders.Add(row);
        foreach (var line in request.Items)
        {
            if (!await Db.MilkProducts.AnyAsync(x => x.TenantId == tenant && x.Id == line.ProductId && x.IsActive, ct)) throw new OperationalOperationException("Schedule product is inactive.");
            Db.RecurringCustomerOrderItems.Add(new RecurringCustomerOrderItem { TenantId = tenant, RecurringCustomerOrderId = row.Id, ProductId = line.ProductId, QuantityLitres = line.QuantityLitres });
        }
        AddAudit(tenant, nameof(RecurringCustomerOrder), row.Id, "RecurringScheduleCreated", actor, row.ScheduleCode); await Db.SaveChangesAsync(ct); return row.Id;
    }

    public async Task<int> GenerateRecurringOrdersAsync(DateOnly businessDate, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionManageOrders, ct);
        var schedules = await Db.RecurringCustomerOrders.Where(x => x.TenantId == tenant && x.IsActive && x.StartDate <= businessDate && (!x.EndDate.HasValue || x.EndDate >= businessDate)).ToListAsync(ct);
        var generated = 0;
        foreach (var schedule in schedules)
        {
            var matches = schedule.Frequency switch
            {
                RecurringOrderFrequency.Daily => true,
                RecurringOrderFrequency.Weekly => businessDate.DayOfWeek == schedule.StartDate.DayOfWeek,
                RecurringOrderFrequency.SelectedDays => (schedule.DaysOfWeekMask & (1 << (int)businessDate.DayOfWeek)) != 0,
                _ => false
            };
            if (!matches || await Db.RecurringOrderGenerations.AnyAsync(x => x.TenantId == tenant && x.RecurringCustomerOrderId == schedule.Id && x.BusinessDate == businessDate, ct)) continue;
            await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            if (await Db.RecurringOrderGenerations.AnyAsync(x => x.TenantId == tenant && x.RecurringCustomerOrderId == schedule.Id && x.BusinessDate == businessDate, ct)) { await tx.RollbackAsync(ct); continue; }
            var customer = await CustomerAsync(tenant, schedule.CustomerId, ct); var address = await Db.DistributionCustomerAddresses.SingleAsync(x => x.TenantId == tenant && x.Id == schedule.DeliveryAddressId, ct);
            var order = new CustomerOrder { TenantId = tenant, OrderNumber = $"ORD-{DateTimeOffset.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..24].ToUpperInvariant(), CustomerId = customer.Id,
                DeliveryAddressId = address.Id, DeliveryDate = businessDate, ShiftType = schedule.ShiftType, Status = CustomerOrderStatus.Draft,
                CustomerNameSnapshot = customer.CustomerName, AddressSnapshot = address.AddressLine, RecurringCustomerOrderId = schedule.Id,
                IdempotencyKey = DeterministicKey(schedule.Id, businessDate), CreatedBy = actor };
            Db.CustomerOrders.Add(order);
            var lines = await Db.RecurringCustomerOrderItems.Where(x => x.TenantId == tenant && x.RecurringCustomerOrderId == schedule.Id).ToListAsync(ct);
            foreach (var line in lines)
            {
                var rate = await ResolveRateAsync(tenant, customer.Id, line.ProductId, businessDate, ct);
                var product = await Db.MilkProducts.SingleAsync(x => x.TenantId == tenant && x.Id == line.ProductId, ct);
                Db.CustomerOrderItems.Add(new CustomerOrderItem { TenantId = tenant, CustomerOrderId = order.Id, ProductId = line.ProductId,
                    OrderedQuantityLitres = line.QuantityLitres, RateSnapshot = rate?.RatePerLitre ?? 0m, SellingRateId = rate?.Id, ProductNameSnapshot = product.ProductName });
            }
            Db.RecurringOrderGenerations.Add(new RecurringOrderGeneration { TenantId = tenant, RecurringCustomerOrderId = schedule.Id, BusinessDate = businessDate, CustomerOrderId = order.Id });
            AddAudit(tenant, nameof(CustomerOrder), order.Id, "RecurringDraftGenerated", actor, $"schedule={schedule.ScheduleCode}; businessDate={businessDate}; draft requires review.");
            await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); generated++;
        }
        return generated;
    }

    private static Guid DeterministicKey(Guid id, DateOnly date)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{id:N}:{date:yyyy-MM-dd}")); return new Guid(hash.AsSpan(0, 16));
    }

    public async Task<IReadOnlyList<CustomerOrderSummary>> SearchOrdersAsync(DateOnly? date, CustomerOrderStatus? status, int page, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionView, ct); page = Math.Max(1, page);
        var query = Db.CustomerOrders.AsNoTracking().Where(x => x.TenantId == tenant); if (date.HasValue) query = query.Where(x => x.DeliveryDate == date.Value); if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        var rows = await query.OrderByDescending(x => x.DeliveryDate).ThenBy(x => x.OrderNumber).Skip((page - 1) * 50).Take(50).ToListAsync(ct);
        var result = new List<CustomerOrderSummary>(); foreach (var row in rows) result.Add(await GetOrderSummaryAsync(row, ct)); return result;
    }

    public async Task<DeliveryRoute> CreateRouteAsync(DeliveryRouteRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionPlanDispatch, ct);
        var code = Normalize(request.RouteCode, 32, "Route code").ToUpperInvariant(); if (await Db.DeliveryRoutes.AnyAsync(x => x.TenantId == tenant && x.RouteCode == code, ct)) throw new OperationalOperationException("Route code already exists.");
        if (request.CentreId.HasValue) await EnsureCentreScopeAsync(request.CentreId.Value, ct);
        var row = new DeliveryRoute { TenantId = tenant, RouteCode = code, RouteName = Normalize(request.RouteName, 120, "Route name"), CentreId = request.CentreId, ShiftType = request.ShiftType };
        Db.DeliveryRoutes.Add(row); AddAudit(tenant, nameof(DeliveryRoute), row.Id, "DeliveryRouteCreated", actor, code); await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<DeliveryRouteStop> AddRouteStopAsync(DeliveryRouteStopRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionPlanDispatch, ct);
        if (request.Sequence <= 0 || request.PlannedQuantityLitres < 0) throw new OperationalOperationException("Route stop sequence or planned quantity is invalid.");
        var route = await Db.DeliveryRoutes.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.DeliveryRouteId && x.IsActive, ct) ?? throw new OperationalOperationException("Active delivery route not found.");
        _ = await CustomerAsync(tenant, request.CustomerId, ct);
        if (!await Db.DistributionCustomerAddresses.AnyAsync(x => x.TenantId == tenant && x.Id == request.AddressId && x.CustomerId == request.CustomerId && x.IsActive, ct)) throw new OperationalOperationException("Active customer address not found.");
        if (await Db.DeliveryRouteStops.AnyAsync(x => x.TenantId == tenant && x.DeliveryRouteId == route.Id && x.Sequence == request.Sequence && x.IsActive, ct)) throw new OperationalOperationException("That route sequence is already assigned.");
        var row = new DeliveryRouteStop { TenantId = tenant, DeliveryRouteId = route.Id, CustomerId = request.CustomerId, AddressId = request.AddressId, Sequence = request.Sequence, PlannedQuantityLitres = request.PlannedQuantityLitres };
        Db.DeliveryRouteStops.Add(row); AddAudit(tenant, nameof(DeliveryRouteStop), row.Id, "RouteStopAdded", actor, $"route={route.RouteCode}; stop={request.Sequence}; customer={request.CustomerId}."); await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<DistributionVehicleProfile> SaveVehicleProfileAsync(DistributionVehicleProfileRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionPlanDispatch, ct);
        if (request.CapacityLitres <= 0 || (!request.SupportsCowMilk && !request.SupportsBuffaloMilk && !request.SupportsMixedMilk)) throw new OperationalOperationException("Vehicle needs positive capacity and at least one milk type capability.");
        if (!await Db.ExpenseVehicles.AnyAsync(x => x.TenantId == tenant && x.Id == request.ExpenseVehicleId && x.IsActive, ct)) throw new OperationalOperationException("Choose an active vehicle from the shared fleet.");
        var row = await Db.DistributionVehicleProfiles.SingleOrDefaultAsync(x => x.TenantId == tenant && x.ExpenseVehicleId == request.ExpenseVehicleId, ct);
        if (row is null) { row = new DistributionVehicleProfile { TenantId = tenant, ExpenseVehicleId = request.ExpenseVehicleId }; Db.DistributionVehicleProfiles.Add(row); }
        row.CapacityLitres = request.CapacityLitres; row.SupportsCowMilk = request.SupportsCowMilk; row.SupportsBuffaloMilk = request.SupportsBuffaloMilk; row.SupportsMixedMilk = request.SupportsMixedMilk; row.IsAvailable = true;
        AddAudit(tenant, nameof(DistributionVehicleProfile), row.Id, "VehicleDistributionProfileSaved", actor, $"capacity={row.CapacityLitres} L."); await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<DeliveryRouteAssignment> AssignRouteAsync(RouteAssignmentRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionPlanDispatch, ct);
        var route = await Db.DeliveryRoutes.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.RouteId && x.IsActive, ct) ?? throw new OperationalOperationException("Active delivery route not found.");
        var worker = await Db.Workers.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.DriverWorkerId && x.WorkerType == WorkerType.Driver && x.EmploymentStatus == WorkerEmploymentStatus.Active, ct) ?? throw new OperationalOperationException("Select an active Worker of type Driver.");
        var vehicle = await Db.DistributionVehicleProfiles.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.VehicleProfileId && x.IsAvailable, ct) ?? throw new OperationalOperationException("Select an available vehicle profile.");
        if (await Db.DeliveryRouteAssignments.AnyAsync(x => x.TenantId == tenant && x.BusinessDate == request.BusinessDate && x.IsActive && (x.DriverWorkerId == worker.Id || x.VehicleProfileId == vehicle.Id), ct)) throw new OperationalOperationException("The driver or vehicle is already assigned on this date.", isConflict: true);
        var row = new DeliveryRouteAssignment { TenantId = tenant, DeliveryRouteId = route.Id, BusinessDate = request.BusinessDate, DriverWorkerId = worker.Id, VehicleProfileId = vehicle.Id };
        Db.DeliveryRouteAssignments.Add(row); AddAudit(tenant, nameof(DeliveryRouteAssignment), row.Id, "RouteAssignmentCreated", actor, $"route={route.RouteCode}; worker={worker.Id}; vehicle={vehicle.Id}; date={request.BusinessDate}."); await Db.SaveChangesAsync(ct); return row;
    }

    private static void CheckVersion(string? expected, byte[] actual)
    {
        if (string.IsNullOrWhiteSpace(expected)) return;
        byte[] parsed; try { parsed = Convert.FromBase64String(expected); } catch { throw new OperationalOperationException("The concurrency token is invalid."); }
        if (parsed.Length > 0 && actual.Length > 0 && !CryptographicOperations.FixedTimeEquals(parsed, actual)) throw new OperationalOperationException("This record changed since you opened it. Reload and retry.", isConflict: true);
    }
}
