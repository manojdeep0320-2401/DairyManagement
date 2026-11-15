using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ViewDistribution)]
[DairyManagement.Core.Security.SaasFeature("DISTRIBUTION")]
public sealed class DistributionController(IDistributionService distribution, ApplicationDbContext db, ITenantContext tenantContext) : Controller
{
    private Guid TenantId => tenantContext.TenantId is Guid id && !tenantContext.IsPlatformAdmin ? id : throw new UnauthorizedAccessException("A dairy tenant is required.");

    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        try
        {
            var end = to ?? DateOnly.FromDateTime(DateTime.Today); var start = from ?? end.AddDays(-6);
            var report = await distribution.GetReportSummaryAsync(start, end, null, ct);
            return View("Index", new DistributionPageViewModel { PageKey = "dashboard", Title = "Milk distribution", Description = "Customer deliveries, stock movement and receivables in one tenant-scoped workspace.",
                From = start, To = end, Metrics = [new("Dispatched", $"{report.DispatchedLitres:N3} L"), new("Delivered", $"{report.DeliveredLitres:N3} L"),
                    new("Returned", $"{report.ReturnedLitres:N3} L"), new("Wastage", $"{report.WastageLitres:N3} L"), new("Sales", report.SalesAmount.ToString("C")),
                    new("Receipts", report.ReceiptsAmount.ToString("C")), new("Outstanding", report.OutstandingAmount.ToString("C")), new("Open deliveries", report.OpenDeliveries.ToString())] });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { return View("Index", new DistributionPageViewModel { PageKey = "dashboard", Title = "Milk distribution", Description = ex.Message }); }
    }

    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> Customers(string? search, CancellationToken ct)
    {
        try { var rows = await distribution.SearchCustomersAsync(search, 1, 100, ct); return View("Index", Page("customers", "Customers", "Maintain customer accounts, payment terms and credit limits.",
            ["Code", "Customer", "Type", "Phone", "Credit limit", "Outstanding", "Status"], rows.Select(x => Row([x.CustomerCode, x.CustomerName, x.CustomerType.ToString(), x.MobileNumber ?? "—", x.CreditLimit.ToString("N2"), x.Outstanding.ToString("N2"), x.IsActive ? "Active" : "Inactive"], x.Id)), search: search, customers: await CustomerOptions(ct))); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> CreateCustomer(DistributionCustomerForm form, CancellationToken ct)
    {
        if (!Enum.TryParse<DistributionCustomerType>(form.CustomerType, out var type)) ModelState.AddModelError(nameof(form.CustomerType), "Choose a supported customer type.");
        if (!ModelState.IsValid) return await Customers(null, ct);
        return await Mutate(async () => await distribution.CreateCustomerAsync(new(form.CustomerCode, form.CustomerName, type,
            form.MobileNumber, form.Email, form.BillingAddress, form.TaxRegistrationNumber, form.CreditLimit, form.PaymentTermsDays, true), ct), "Customer created.", nameof(Customers));
    }

    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> Addresses(Guid customerId, CancellationToken ct)
    {
        try
        {
            var addresses = await distribution.GetAddressesAsync(customerId, ct);
            return View("Index", Page("addresses", "Customer addresses", "Delivery locations for the selected customer.", ["Label", "Address", "City", "Postal code", "Default"],
                addresses.Select(x => Row([x.Label, x.AddressLine, x.City ?? "—", x.PostalCode ?? "—", x.IsDefault ? "Yes" : "No"], x.Id)), customers: await CustomerOptions(ct), selectedCustomerId: customerId));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> AddAddress(DistributionAddressForm form, CancellationToken ct)
        => await Mutate(async () => await distribution.AddAddressAsync(new(form.CustomerId, form.Label, form.AddressLine, form.City, form.District, form.State, form.PostalCode, form.Latitude, form.Longitude, form.IsDefault), ct), "Address added.", nameof(Addresses), new { customerId = form.CustomerId });

    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> Products(string? search, CancellationToken ct)
    {
        try { var rows = await distribution.SearchProductsAsync(search, ct); return View("Index", Page("products", "Milk products", "Products and permitted source milk types.", ["Code", "Product", "Milk type", "Unit", "Mixed batches", "Status"], rows.Select(x => Row([x.ProductCode, x.ProductName, x.RequiresMixedBatch ? "Mixed" : x.MilkType?.ToString() ?? "Any pure milk", x.UnitOfMeasure, x.RequiresMixedBatch ? "Required" : "No", x.IsActive ? "Active" : "Inactive"], x.Id)))); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> CreateProduct(DistributionProductForm form, CancellationToken ct)
    {
        MilkType? milkType = null;
        if (!string.IsNullOrWhiteSpace(form.MilkType)) { if (Enum.TryParse<MilkType>(form.MilkType, out var parsed)) milkType = parsed; else ModelState.AddModelError(nameof(form.MilkType), "Choose Cow or Buffalo milk."); }
        if (!ModelState.IsValid) return await Products(null, ct);
        return await Mutate(async () => await distribution.CreateProductAsync(new(form.ProductCode, form.ProductName, milkType, form.UnitOfMeasure, form.RequiresMixedBatch, true), ct), "Product created.", nameof(Products));
    }

    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> Rates(CancellationToken ct)
    {
        try { var tenant = TenantId; var rows = await db.CustomerSellingRates.AsNoTracking().Where(x => x.TenantId == tenant).OrderByDescending(x => x.EffectiveFrom).Take(100).ToListAsync(ct);
            var data = new List<DistributionGridRow>(); foreach (var rate in rows) { var customer = rate.CustomerId.HasValue ? await db.DistributionCustomers.Where(x => x.TenantId == tenant && x.Id == rate.CustomerId).Select(x => x.CustomerName).SingleOrDefaultAsync(ct) : "Tenant default";
                var product = await db.MilkProducts.Where(x => x.TenantId == tenant && x.Id == rate.ProductId).Select(x => x.ProductName).SingleAsync(ct); data.Add(Row([customer ?? "—", product, rate.RatePerLitre.ToString("N4"), rate.EffectiveFrom.ToString(), rate.EffectiveTo?.ToString() ?? "Open", rate.Status.ToString()], rate.Id, Convert.ToBase64String(rate.RowVersion))); }
            return View("Index", Page("rates", "Selling rates", "Effective-dated customer rates require a second user to approve them.", ["Customer", "Product", "Rate / L", "From", "To", "Status"], data, customers: await CustomerOptions(ct), products: await ProductOptions(ct))); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> CreateRate(DistributionRateForm form, CancellationToken ct)
        => await Mutate(async () => await distribution.CreateRateDraftAsync(new(form.CustomerId, form.ProductId, form.RatePerLitre, form.EffectiveFrom, form.EffectiveTo, form.Reason), ct), "Rate submitted for approval.", nameof(Rates));
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> ApproveRate(Guid id, string reason, CancellationToken ct)
        => await Mutate(async () => await distribution.ApproveRateAsync(id, reason, ct), "Rate approved.", nameof(Rates));

    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> Orders(DateOnly? date, CustomerOrderStatus? status, CancellationToken ct)
    {
        try { var rows = await distribution.SearchOrdersAsync(date, status, 1, ct); return View("Index", Page("orders", "Customer orders", "Confirmed orders retain their selling-rate snapshots.", ["Order", "Customer", "Delivery date", "Shift", "Quantity", "Status"], rows.Select(x => Row([x.OrderNumber, x.CustomerName, x.DeliveryDate.ToString(), x.ShiftType.ToString(), x.OrderedQuantityLitres.ToString("N3"), x.Status.ToString()], x.Id)), customers: await CustomerOptions(ct), products: await ProductOptions(ct))); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> CreateOrder(DistributionOrderForm form, CancellationToken ct)
    {
        if (!Enum.TryParse<ShiftType>(form.ShiftType, out var shift)) ModelState.AddModelError(nameof(form.ShiftType), "Choose a shift.");
        if (!ModelState.IsValid) return await Orders(null, null, ct);
        return await Mutate(async () => await distribution.CreateOrderAsync(new(form.CustomerId, form.AddressId, form.DeliveryDate, shift, Guid.NewGuid(), form.Notes,
            [new CustomerOrderLineRequest(form.ProductId, form.QuantityLitres)]), ct), "Customer order created as a draft.", nameof(Orders));
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> ConfirmOrder(Guid id, string? expectedVersion, CancellationToken ct)
        => await Mutate(async () => await distribution.ConfirmOrderAsync(id, expectedVersion, ct), "Order confirmed.", nameof(Orders));
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> CancelOrder(Guid id, string reason, CancellationToken ct)
        => await Mutate(async () => await distribution.CancelOrderAsync(id, reason, ct), "Order cancelled.", nameof(Orders));

    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> RecurringOrders(CancellationToken ct)
    {
        try { var tenant = TenantId; var rows = await db.RecurringCustomerOrders.AsNoTracking().Where(x => x.TenantId == tenant).OrderByDescending(x => x.CreatedAtUtc).Take(100).ToListAsync(ct);
            var data = new List<DistributionGridRow>(); foreach (var r in rows) { var name = await db.DistributionCustomers.Where(x => x.TenantId == tenant && x.Id == r.CustomerId).Select(x => x.CustomerName).SingleAsync(ct); data.Add(Row([r.ScheduleCode, name, r.Frequency.ToString(), r.StartDate.ToString(), r.EndDate?.ToString() ?? "Open", r.IsActive ? "Active" : "Paused"], r.Id)); }
            return View("Index", Page("recurring", "Recurring orders", "Scheduled orders are generated idempotently for a tenant business date.", ["Schedule", "Customer", "Frequency", "Starts", "Ends", "Status"], data, customers: await CustomerOptions(ct), products: await ProductOptions(ct))); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> CreateRecurringOrder(Guid customerId, Guid addressId, Guid productId, decimal quantityLitres, string frequency, int daysOfWeekMask, ShiftType shiftType, DateOnly startDate, DateOnly? endDate, CancellationToken ct)
    {
        if (!Enum.TryParse<RecurringOrderFrequency>(frequency, out var parsed)) return BadRequest("Invalid recurring frequency.");
        return await Mutate(async () => await distribution.CreateRecurringOrderAsync(new($"SCH-{Guid.NewGuid():N}"[..16].ToUpperInvariant(), customerId, addressId, parsed, daysOfWeekMask, shiftType, startDate, endDate,
            [new CustomerOrderLineRequest(productId, quantityLitres)]), ct), "Recurring order schedule created.", nameof(RecurringOrders));
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> GenerateRecurringOrders(DateOnly? businessDate, CancellationToken ct)
        => await Mutate(async () => await distribution.GenerateRecurringOrdersAsync(businessDate ?? DateOnly.FromDateTime(DateTime.Today), ct), "Recurring order generation completed.", nameof(RecurringOrders));

    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> Routes(CancellationToken ct)
    {
        try { var tenant = TenantId; var routes = await db.DeliveryRoutes.AsNoTracking().Where(x => x.TenantId == tenant).OrderBy(x => x.RouteName).Take(100).ToListAsync(ct);
            var data = routes.Select(x => Row([x.RouteCode, x.RouteName, x.ShiftType.ToString(), x.IsActive ? "Active" : "Inactive", x.CentreId?.ToString() ?? "Any centre"], x.Id));
            return View("Index", Page("routes", "Delivery routes", "Delivery routes are distinct from milk collection routes.", ["Code", "Route", "Shift", "Status", "Centre"], data, customers: await CustomerOptions(ct), addresses: await AddressOptions(ct), centres: await CentreOptions(ct), workers: await DriverOptions(ct), vehicles: await VehicleOptions(ct), routes: routes.Select(x => Option(x.Id, x.RouteName)).ToList())); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> CreateRoute(DistributionRouteForm form, CancellationToken ct)
    {
        if (!Enum.TryParse<ShiftType>(form.ShiftType, out var shift)) return BadRequest("Invalid shift.");
        return await Mutate(async () => await distribution.CreateRouteAsync(new(form.RouteCode, form.RouteName, form.CentreId, shift), ct), "Delivery route created.", nameof(Routes));
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> AddRouteStop(DistributionRouteStopForm form, CancellationToken ct)
        => await Mutate(async () => await distribution.AddRouteStopAsync(new(form.RouteId, form.CustomerId, form.AddressId, form.Sequence, form.PlannedQuantityLitres), ct), "Customer stop added to route.", nameof(Routes));
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> SaveVehicleProfile(DistributionVehicleForm form, CancellationToken ct)
        => await Mutate(async () => await distribution.SaveVehicleProfileAsync(new(form.ExpenseVehicleId, form.CapacityLitres, form.SupportsCowMilk, form.SupportsBuffaloMilk, form.SupportsMixedMilk), ct), "Vehicle profile saved.", nameof(Routes));
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> AssignRoute(DistributionAssignmentForm form, CancellationToken ct)
        => await Mutate(async () => await distribution.AssignRouteAsync(new(form.RouteId, form.BusinessDate, form.DriverWorkerId, form.VehicleProfileId), ct), "Driver and vehicle assigned to route.", nameof(Routes));

    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> Availability(Guid? centreId, CancellationToken ct)
    {
        try { var tenant = TenantId; var centres = await CentreOptions(ct); var selected = centreId ?? (centres.Count == 1 ? Guid.Parse(centres[0].Value!) : Guid.Empty);
            var stock = selected == Guid.Empty ? [] : await distribution.GetAvailabilityAsync(selected, null, ct);
            return View("Index", Page("availability", "Milk stock availability", "Available quantity excludes active dispatch reservations and ineligible quality stock.", ["Centre", "Tank", "Batch", "Milk", "Eligible", "Reserved", "Available", "Quality"],
                stock.Select(x => Row([x.CentreId.ToString(), x.TankId.ToString(), x.BatchId.ToString(), x.IsMixed ? "Mixed" : x.MilkType.ToString(), x.PhysicalQuantityLitres.ToString("N3"), x.ReservedQuantityLitres.ToString("N3"), x.AvailableQuantityLitres.ToString("N3"), x.QualityStatus.ToString()])), centres: centres, selectedDispatchId: selected)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> Dispatches(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        try { var tenant = TenantId; var query = db.DistributionDispatches.AsNoTracking().Where(x => x.TenantId == tenant); if (from.HasValue) query = query.Where(x => x.DispatchDate >= from); if (to.HasValue) query = query.Where(x => x.DispatchDate <= to);
            var rows = await query.OrderByDescending(x => x.DispatchDate).Take(100).ToListAsync(ct); var data = new List<DistributionGridRow>();
            foreach (var x in rows) { var route = await db.DeliveryRoutes.Where(r => r.TenantId == tenant && r.Id == x.DeliveryRouteId).Select(r => r.RouteName).SingleAsync(ct); data.Add(Row([x.DispatchNumber, route, x.DispatchDate.ToString(), x.ShiftType.ToString(), x.Status.ToString(), Convert.ToBase64String(x.RowVersion)], x.Id, Convert.ToBase64String(x.RowVersion))); }
            return View("Index", Page("dispatches", "Dispatch planning", "Plan against eligible stock, reserve before approval, then post immutable stock movements.", ["Dispatch", "Route", "Date", "Shift", "Status", "Version"], data,
                centres: await CentreOptions(ct), routes: await RouteOptions(ct), assignments: await RouteAssignmentOptions(ct), orderItems: await OrderItemOptions(ct), tanks: await TankOptions(ct), batches: await BatchOptions(ct), From: from, To: to)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistributionDispatch)]
    public async Task<IActionResult> CreateDispatch(DistributionDispatchForm form, CancellationToken ct)
    {
        if (!Enum.TryParse<ShiftType>(form.ShiftType, out var shift)) return BadRequest("Invalid shift.");
        return await Mutate(async () => await distribution.CreateDispatchAsync(new(form.DispatchNumber, form.CentreId, form.RouteId, form.RouteAssignmentId, form.DispatchDate, shift, Guid.NewGuid(),
            [new DistributionDispatchLineRequest(form.OrderItemId, form.TankId, form.BatchId, form.QuantityLitres)]), ct), "Draft dispatch created.", nameof(Dispatches));
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistributionDispatch)]
    public async Task<IActionResult> SubmitDispatch(Guid id, string expectedVersion, CancellationToken ct)
        => await Mutate(async () => await distribution.SubmitDispatchAsync(id, expectedVersion, ct), "Stock reserved; dispatch submitted for approval.", nameof(Dispatches));
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ApproveDistributionDispatch)]
    public async Task<IActionResult> ApproveDispatch(Guid id, string expectedVersion, string reason, CancellationToken ct)
        => await Mutate(async () => await distribution.ApproveDispatchAsync(id, expectedVersion, reason, ct), "Dispatch approved.", nameof(Dispatches));
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistributionDispatch)]
    public async Task<IActionResult> PostDispatch(Guid id, string expectedVersion, CancellationToken ct)
        => await Mutate(async () => await distribution.PostDispatchAsync(id, expectedVersion, ct), "Dispatch posted to stock ledger.", nameof(Dispatches));

    [HttpGet, Authorize(Policy = DairyPolicies.ConfirmDistributionDelivery)]
    public async Task<IActionResult> Deliveries(CancellationToken ct)
    {
        try { var tenant = TenantId; var query = from d in db.DistributionDispatches.AsNoTracking() join a in db.DeliveryRouteAssignments.AsNoTracking() on new { d.RouteAssignmentId, d.TenantId } equals new { RouteAssignmentId = (Guid?)a.Id, a.TenantId }
            where d.TenantId == tenant && (d.Status == DistributionDispatchStatus.InTransit || d.Status == DistributionDispatchStatus.PartiallyDelivered || d.Status == DistributionDispatchStatus.Delivered) select new { d, a };
            if (!tenantContext.IsOwner && !tenantContext.IsManager) { var user = tenantContext.UserId; var workerId = await db.Workers.Where(x => x.TenantId == tenant && x.ApplicationUserId == user).Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct); if (!workerId.HasValue) return Forbid(); query = query.Where(x => x.a.DriverWorkerId == workerId.Value); }
            var rows = await query.OrderByDescending(x => x.d.DispatchDate).Take(100).Select(x => x.d).ToListAsync(ct); var data = rows.Select(x => Row([x.DispatchNumber, x.DispatchDate.ToString(), x.ShiftType.ToString(), x.Status.ToString()], x.Id));
            var confirmations = await AccessibleDeliveryConfirmations(ct);
            var confirmationIds = confirmations.Select(x => x.Id).ToArray();
            var proofs = await (from proof in db.DeliveryProofs.AsNoTracking()
                join confirmation in db.DeliveryConfirmations.AsNoTracking() on new { Id = proof.DeliveryConfirmationId, proof.TenantId } equals new { Id = confirmation.Id, confirmation.TenantId }
                where proof.TenantId == tenant && confirmationIds.Contains(confirmation.Id)
                orderby proof.UploadedAtUtc descending
                select new DistributionProofItem(proof.Id, confirmation.ConfirmedAtUtc.ToString(), proof.UploadedAtUtc, proof.ContentType)).Take(100).ToListAsync(ct);
            return View("Index", Page("deliveries", "Delivery confirmation", "Record completed, partial or failed customer delivery. GPS and proof are optional.", ["Dispatch", "Date", "Shift", "Status"], data, customers: await CustomerOptions(ct), dispatches: rows.Select(x => Option(x.Id, x.DispatchNumber)).ToList(), dispatchItems: await DispatchItemOptions(ct), addresses: await AddressOptions(ct), deliveryConfirmations: confirmations.Select(x => Option(x.Id, x.ConfirmedAtUtc.ToLocalTime().ToString("g"))).ToList(), proofs: proofs)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ConfirmDistributionDelivery)]
    public async Task<IActionResult> ConfirmDelivery(DistributionDeliveryForm form, CancellationToken ct)
    {
        if (!Enum.TryParse<DeliveryStatus>(form.Status, out var status)) return BadRequest("Invalid delivery status.");
        DeliveryFailureReason? failure = null; if (!string.IsNullOrWhiteSpace(form.FailureReason)) { if (Enum.TryParse<DeliveryFailureReason>(form.FailureReason, out var parsed)) failure = parsed; else return BadRequest("Invalid failure category."); }
        return await Mutate(async () => await distribution.ConfirmDeliveryAsync(new(form.DispatchId, form.CustomerId, form.AddressId, status, DateTimeOffset.UtcNow, Guid.NewGuid(), form.ReceiverName,
            form.ReceiverPhone, failure, form.Reason, form.Latitude, form.Longitude, form.GpsAccuracyMeters, form.GpsCapturedAtUtc,
            [new DeliveryConfirmationLineRequest(form.DispatchItemId, form.DeliveredQuantityLitres, form.ReturnedQuantityLitres, form.Reason)]), ct), "Delivery confirmation recorded.", nameof(Deliveries));
    }
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(10_500_000), Authorize(Policy = DairyPolicies.ConfirmDistributionDelivery)]
    public async Task<IActionResult> UploadProof(Guid confirmationId, IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length is <= 0 or > 10_485_760) return BadRequest("Proof must be between 1 byte and 10 MB.");
        await using var stream = new MemoryStream(); await file.CopyToAsync(stream, ct);
        return await Mutate(async () => await distribution.AddDeliveryProofAsync(confirmationId, file.ContentType, stream.ToArray(), ct), "Delivery proof stored securely.", nameof(Deliveries));
    }

    [HttpGet, Authorize(Policy = DairyPolicies.ViewDistribution)]
    public async Task<IActionResult> DeliveryProof(Guid id, CancellationToken ct)
    {
        try
        {
            var proof = await distribution.ReadDeliveryProofAsync(id, ct);
            return proof is null ? NotFound() : File(proof.Value.Content, proof.Value.ContentType, $"delivery-proof-{id:N}");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistributionReturns)]
    public async Task<IActionResult> Returns(CancellationToken ct)
    {
        try { var tenant = TenantId; var rows = await db.MilkReturns.AsNoTracking().Where(x => x.TenantId == tenant).OrderByDescending(x => x.ReceivedAtUtc).Take(100).ToListAsync(ct); var data = new List<DistributionGridRow>();
            foreach (var x in rows) data.Add(Row([x.ReturnNumber, x.Reason, x.ReceivedAtUtc.ToLocalTime().ToString("g"), x.Status.ToString(), x.TemperatureCelsius?.ToString("N1") ?? "—"], x.Id));
            return View("Index", Page("returns", "Milk returns", "All return milk enters a quarantine-only tank and needs a quality review.", ["Return", "Reason", "Received", "Status", "Temperature °C"], data,
                dispatches: await InTransitDispatchOptions(ct), deliveryConfirmations: await DeliveryConfirmationOptions(ct), dispatchItems: await DispatchItemOptions(ct), tanks: await QuarantineTankOptions(ct))); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistributionReturns)]
    public async Task<IActionResult> ReceiveReturn(DistributionReturnForm form, CancellationToken ct)
        => await Mutate(async () => await distribution.ReceiveReturnAsync(new(form.DispatchId, form.DeliveryConfirmationId, form.QuarantineTankId, form.Reason, form.TemperatureCelsius, Guid.NewGuid(),
            [new MilkReturnLineRequest(form.DispatchItemId, form.QuantityLitres)]), ct), "Returned milk received into quarantine.", nameof(Returns));

    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistributionReturns)]
    public async Task<IActionResult> QualityReview(CancellationToken ct)
    {
        try { var tenant = TenantId; var rows = await db.MilkReturnItems.AsNoTracking().Where(x => x.TenantId == tenant).OrderByDescending(x => x.QualityStatus).Take(100).ToListAsync(ct);
            var data = rows.Select(x => Row([x.Id.ToString(), x.QuantityLitres.ToString("N3"), x.QualityStatus.ToString(), x.ReleasedQuantityLitres.ToString("N3"), x.WastedQuantityLitres.ToString("N3")], x.Id));
            var standards = await db.MilkQualityStandards.AsNoTracking().Where(x => x.TenantId == tenant && x.Status == MilkQualityStandardStatus.Approved).OrderBy(x => x.MilkType).ThenBy(x => x.EffectiveFrom).Select(x => new SelectListItem(x.MilkType + " · " + x.EffectiveFrom + " · v" + x.VersionNumber, x.Id.ToString())).ToListAsync(ct);
            return View("Index", Page("quality", "Return quality review", "Only a current approved quality standard and negative adulteration tests can release return milk.", ["Return item", "Litres", "Quality status", "Released", "Wasted"], data, returnItems: rows.Select(x => Option(x.Id, x.Id.ToString())).ToList(), tanks: await SaleableTankOptions(ct), qualityStandards: standards)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistributionReturns)]
    public async Task<IActionResult> InspectReturn(Guid returnItemId, Guid qualityStandardId, decimal? fatPercentage, decimal? snfPercentage, decimal? temperatureCelsius,
        MilkAdulterationTestType[]? assayTypes, MilkAdulterationResult[]? assayResults, string[]? assayMethods, string testMethod, CancellationToken ct)
    {
        if (assayTypes is null || assayResults is null || assayTypes.Length != assayResults.Length || (assayMethods is not null && assayMethods.Length != assayTypes.Length))
            return BadRequest("Submit one result for every listed adulteration test.");
        var assays = assayTypes.Select((type, index) => new ReturnQualityAssayRequest(type, assayResults[index], assayMethods is null ? null : assayMethods[index])).ToArray();
        var request = new ReturnInspectionRequest(returnItemId, qualityStandardId == Guid.Empty ? null : qualityStandardId, fatPercentage, snfPercentage, temperatureCelsius, null, null, null, null, null, testMethod, null, assays);
        return await Mutate(async () => await distribution.RecordReturnInspectionAsync(request, ct), "Return inspection recorded.", nameof(QualityReview));
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistributionReturns)]
    public async Task<IActionResult> ApproveDisposition(Guid returnItemId, ReturnDisposition disposition, Guid destinationTankId, string reason, CancellationToken ct)
        => await Mutate(async () => { await distribution.ApproveReturnDispositionAsync(returnItemId, new(disposition, reason, destinationTankId), ct); return true; }, "Return disposition approved.", nameof(QualityReview));

    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistributionReturns)]
    public async Task<IActionResult> Wastage(CancellationToken ct)
    {
        try { var tenant = TenantId; var rows = await db.DistributionWastages.AsNoTracking().Where(x => x.TenantId == tenant).OrderByDescending(x => x.RequestedAtUtc).Take(100).ToListAsync(ct);
            return View("Index", Page("wastage", "Milk wastage", "Wastage requires a separate reviewer and posts a compensating stock movement.", ["Wastage", "Source", "Litres", "Reason", "Status"], rows.Select(x => Row([x.WastageNumber, x.MilkReturnItemId.HasValue ? "Returned milk" : "In transit", x.QuantityLitres.ToString("N3"), x.Reason, x.Status.ToString()], x.Id, Convert.ToBase64String(x.RowVersion))),
                returnItems: await ReturnItemOptions(ct), dispatchItems: await DispatchItemOptions(ct))); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistributionReturns)]
    public async Task<IActionResult> RequestWastage(Guid? returnItemId, Guid? dispatchItemId, decimal quantityLitres, string reason, CancellationToken ct)
    {
        if (returnItemId.HasValue == dispatchItemId.HasValue) return BadRequest("Choose either one return item or one in-transit dispatch item.");
        return await Mutate(async () => await distribution.RequestWastageAsync(new(returnItemId, dispatchItemId, Guid.Empty, Guid.Empty, quantityLitres, reason, Guid.NewGuid()), ct), "Wastage submitted for approval.", nameof(Wastage));
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> ReviewWastage(Guid id, bool approve, string reason, string expectedVersion, CancellationToken ct)
        => await Mutate(async () => await distribution.ReviewWastageAsync(id, approve, reason, expectedVersion, ct), "Wastage decision recorded.", nameof(Wastage));

    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public async Task<IActionResult> Invoices(Guid? customerId, bool overdueOnly, CancellationToken ct)
    {
        try { var rows = await distribution.SearchInvoicesAsync(customerId, overdueOnly, 1, ct); return View("Index", Page("invoices", "Customer invoices", "Only confirmed, previously unbilled delivery lines can be invoiced.", ["Invoice", "Customer", "Date", "Due", "Total", "Paid", "Status"], rows.Select(x => Row([x.InvoiceNumber, x.CustomerName, x.InvoiceDate.ToString(), x.DueDate.ToString(), x.TotalAmount.ToString("N2"), x.PaidAmount.ToString("N2"), x.Status.ToString()], x.Id)), customers: await CustomerOptions(ct), invoices: await InvoiceOptions(ct), dispatchItems: await UnbilledDeliveryLineOptions(ct))); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public async Task<IActionResult> CreateInvoice(DistributionInvoiceForm form, CancellationToken ct)
        => await Mutate(async () => await distribution.CreateInvoiceAsync(new(form.CustomerId, form.InvoiceDate, Guid.NewGuid(), [new InvoiceDeliveryLineRequest(form.DeliveryConfirmationItemId, form.DiscountAmount)], form.Reason), ct), "Invoice posted.", nameof(Invoices));
    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public async Task<IActionResult> InvoicePdf(Guid id, CancellationToken ct)
    { try { return File(await distribution.RenderInvoicePdfAsync(id, ct), "application/pdf", $"invoice-{id:N}.pdf"); } catch (UnauthorizedAccessException) { return Forbid(); } catch (OperationalOperationException ex) { return NotFound(ex.Message); } }

    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public async Task<IActionResult> Payments(CancellationToken ct)
    {
        try { var tenant = TenantId; var rows = await db.CustomerPayments.AsNoTracking().Where(x => x.TenantId == tenant).OrderByDescending(x => x.BusinessDate).Take(100).ToListAsync(ct);
            var data = new List<DistributionGridRow>(); foreach (var x in rows) { var name = await db.DistributionCustomers.Where(c => c.TenantId == tenant && c.Id == x.CustomerId).Select(c => c.CustomerName).SingleAsync(ct); data.Add(Row([x.PaymentNumber, name, x.Method.ToString(), x.Amount.ToString("N2"), x.BusinessDate.ToString(), x.Reference ?? "—", x.Status.ToString()], x.Id)); }
            return View("Index", Page("payments", "Customer payments", "Customer receipts are posted to customer receivables and never to farmer payables.", ["Payment", "Customer", "Method", "Amount", "Date", "Reference", "Status"], data, customers: await CustomerOptions(ct), invoices: await InvoiceOptions(ct))); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public async Task<IActionResult> RecordPayment(DistributionPaymentForm form, CancellationToken ct)
    {
        if (!Enum.TryParse<CustomerPaymentMethod>(form.Method, out var method)) return BadRequest("Invalid payment method.");
        var allocations = form.InvoiceIds.Zip(form.AllocationAmounts, (invoiceId, amount) => new CustomerPaymentAllocationRequest(invoiceId, amount))
            .Where(x => x.InvoiceId != Guid.Empty && x.Amount > 0).ToArray();
        return await Mutate(async () => await distribution.RecordPaymentAsync(new(form.CustomerId, method, form.Amount, form.BusinessDate, form.Reference, Guid.NewGuid(), allocations), ct), "Customer payment recorded.", nameof(Payments));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public async Task<IActionResult> ConfirmBankPayment(Guid paymentId, string reference, Guid? invoiceId, decimal allocationAmount, CancellationToken ct)
    {
        var allocations = invoiceId.HasValue && invoiceId.Value != Guid.Empty && allocationAmount > 0
            ? new[] { new CustomerPaymentAllocationRequest(invoiceId.Value, allocationAmount) } : [];
        return await Mutate(async () => await distribution.ConfirmBankPaymentAsync(paymentId, reference, allocations, ct), "Bank payment confirmed.", nameof(Payments));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public async Task<IActionResult> ReversePayment(Guid paymentId, decimal amount, string reason, CancellationToken ct)
        => await Mutate(async () => await distribution.ReversePaymentAsync(paymentId, amount, reason, Guid.NewGuid(), ct), "Payment reversal recorded.", nameof(Payments));

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public async Task<IActionResult> CreateCreditNote(Guid invoiceId, decimal amount, string reason, CancellationToken ct)
        => await Mutate(async () => await distribution.CreateCreditNoteAsync(new(invoiceId, amount, reason, Guid.NewGuid()), ct), "Credit note posted.", nameof(Invoices));
    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public async Task<IActionResult> Outstanding(CancellationToken ct)
    {
        try { var rows = await distribution.GetOutstandingAsync(ct); return View("Index", Page("outstanding", "Outstanding receivables", "Credit exposure includes open invoices, committed orders and delivered unbilled quantities.", ["Customer", "Code", "Limit", "Outstanding", "Committed", "Available credit", "Overdue"], rows.Select(x => Row([x.CustomerName, x.CustomerCode, x.CreditLimit.ToString("N2"), x.Outstanding.ToString("N2"), x.CommittedExposure.ToString("N2"), x.AvailableCredit.ToString("N2"), x.IsOverdue ? "Yes" : "No"], x.CustomerId)), customers: await CustomerOptions(ct), orders: await OrderOptions(ct))); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistributionFinance)]
    public async Task<IActionResult> OverrideCredit(Guid customerId, Guid orderId, string reason, CancellationToken ct)
        => await Mutate(async () => await distribution.OverrideCreditAsync(new(customerId, orderId, reason), ct), "Credit override recorded.", nameof(Outstanding));

    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> Reports(DateOnly? from, DateOnly? to, Guid? centreId, CancellationToken ct)
    {
        try { var end = to ?? DateOnly.FromDateTime(DateTime.Today); var start = from ?? end.AddDays(-6);
            var r = await distribution.GetReportSummaryAsync(start, end, centreId, ct);
            var details = await distribution.GetReportDetailsAsync(start, end, centreId, ct);
            return View("Index", new DistributionPageViewModel { PageKey = "reports", Title = "Distribution reports", Description = "Operational volume, sales, receipts and customer receivables for the selected period.", From = start, To = end,
                Centres = await CentreOptions(ct), SelectedCentreId = centreId, ReportDetails = details,
                ReportTables = [new("Daily dispatch", details.DailyDispatches), new("Route deliveries", details.RouteDeliveries),
                    new("Customer sales", details.CustomerSales), new("Product sales", details.ProductSales),
                    new("Returns by reason", details.Returns), new("Wastage by reason", details.Wastage),
                    new("Payment collections", details.PaymentCollections), new("Chilling centre dispatches", details.CentreDispatches),
                    new("Vehicle dispatches", details.VehicleDispatches)],
                Metrics = [new("Dispatched", $"{r.DispatchedLitres:N3} L"), new("Delivered", $"{r.DeliveredLitres:N3} L"), new("Returned", $"{r.ReturnedLitres:N3} L"), new("Wastage", $"{r.WastageLitres:N3} L"), new("Sales", r.SalesAmount.ToString("C")), new("Receipts", r.ReceiptsAmount.ToString("C")), new("Outstanding", r.OutstandingAmount.ToString("C")), new("Open deliveries", r.OpenDeliveries.ToString())] }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpGet, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> Settings(CancellationToken ct)
    {
        try { var tenant = TenantId; var row = await db.TenantDistributionSettings.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant, ct);
            return View("Index", Page("settings", "Distribution settings", "Configure tenant local business dates, reservation expiry and private proof retention.", [], [])); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = DairyPolicies.ManageDistribution)]
    public async Task<IActionResult> SaveSettings(DistributionSettingsForm form, CancellationToken ct)
        => await Mutate(async () => await distribution.SaveSettingsAsync(new(form.TimeZoneId, form.ReservationExpiryHours, form.ProofRetentionDays), ct), "Distribution settings saved.", nameof(Settings));

    private DistributionPageViewModel Page(string key, string title, string description, IReadOnlyList<string> headers,
        IEnumerable<DistributionGridRow> rows, string? search = null, IReadOnlyList<SelectListItem>? customers = null,
        IReadOnlyList<SelectListItem>? products = null, IReadOnlyList<SelectListItem>? addresses = null, IReadOnlyList<SelectListItem>? centres = null,
        IReadOnlyList<SelectListItem>? routes = null, IReadOnlyList<SelectListItem>? assignments = null, IReadOnlyList<SelectListItem>? workers = null, IReadOnlyList<SelectListItem>? vehicles = null,
        IReadOnlyList<SelectListItem>? tanks = null, IReadOnlyList<SelectListItem>? batches = null, IReadOnlyList<SelectListItem>? orders = null,
        IReadOnlyList<SelectListItem>? orderItems = null, IReadOnlyList<SelectListItem>? dispatches = null, IReadOnlyList<SelectListItem>? deliveryConfirmations = null,
        IReadOnlyList<SelectListItem>? returnItems = null, IReadOnlyList<SelectListItem>? invoices = null, IReadOnlyList<SelectListItem>? dispatchItems = null,
        IReadOnlyList<SelectListItem>? qualityStandards = null, IReadOnlyList<DistributionProofItem>? proofs = null,
        Guid? selectedCustomerId = null, Guid? selectedDispatchId = null, DateOnly? From = null, DateOnly? To = null)
        => new() { PageKey = key, Title = title, Description = description, Headers = headers, Rows = rows.ToList(), Search = search, Customers = customers ?? [], Products = products ?? [],
            Addresses = addresses ?? [], Centres = centres ?? [], Routes = routes ?? [], Assignments = assignments ?? [], Workers = workers ?? [], Vehicles = vehicles ?? [], Tanks = tanks ?? [], Batches = batches ?? [], Orders = orders ?? [], OrderItems = orderItems ?? [], Dispatches = dispatches ?? [], DeliveryConfirmations = deliveryConfirmations ?? [], ReturnItems = returnItems ?? [], Invoices = invoices ?? [], DispatchItems = dispatchItems ?? [], QualityStandards = qualityStandards ?? [], Proofs = proofs ?? [], SelectedCustomerId = selectedCustomerId, SelectedDispatchId = selectedDispatchId, From = From, To = To, StatusMessage = TempData["Status"] as string };
    private static DistributionGridRow Row(IReadOnlyList<string> values, Guid? id = null, string? version = null) => new(values, id, version);
    private static SelectListItem Option(Guid id, string text) => new(text, id.ToString());
    private async Task<IReadOnlyList<SelectListItem>> CustomerOptions(CancellationToken ct) => (await distribution.SearchCustomersAsync(null, 1, 100, ct)).Select(x => Option(x.Id, $"{x.CustomerCode} · {x.CustomerName}")).ToList();
    private async Task<IReadOnlyList<SelectListItem>> ProductOptions(CancellationToken ct) => (await distribution.SearchProductsAsync(null, ct)).Select(x => Option(x.Id, x.ProductName)).ToList();
    private async Task<IReadOnlyList<SelectListItem>> CentreOptions(CancellationToken ct) { var t = TenantId; return await db.ChillingCentres.AsNoTracking().Where(x => x.TenantId == t && x.IsActive).OrderBy(x => x.CentreName).Select(x => new SelectListItem(x.CentreName, x.Id.ToString())).ToListAsync(ct); }
    private async Task<IReadOnlyList<SelectListItem>> RouteOptions(CancellationToken ct) { var t = TenantId; return await db.DeliveryRoutes.AsNoTracking().Where(x => x.TenantId == t && x.IsActive).OrderBy(x => x.RouteName).Select(x => new SelectListItem(x.RouteName, x.Id.ToString())).ToListAsync(ct); }
    private async Task<IReadOnlyList<SelectListItem>> RouteAssignmentOptions(CancellationToken ct)
    {
        var t = TenantId;
        var rows = await (from assignment in db.DeliveryRouteAssignments.AsNoTracking()
            join route in db.DeliveryRoutes.AsNoTracking() on new { Id = assignment.DeliveryRouteId, assignment.TenantId } equals new { Id = route.Id, route.TenantId }
            join driver in db.Workers.AsNoTracking() on new { Id = assignment.DriverWorkerId, assignment.TenantId } equals new { Id = driver.Id, driver.TenantId }
            where assignment.TenantId == t && assignment.IsActive && route.IsActive
            orderby assignment.BusinessDate descending
            select new { assignment.Id, assignment.BusinessDate, Route = route.RouteName, Driver = driver.FullName }).Take(100).ToListAsync(ct);
        return rows.Select(x => new SelectListItem($"{x.Route} · {x.BusinessDate:yyyy-MM-dd} · {x.Driver}", x.Id.ToString())).ToArray();
    }
    private async Task<IReadOnlyList<SelectListItem>> AddressOptions(CancellationToken ct) { var t = TenantId; return await db.DistributionCustomerAddresses.AsNoTracking().Where(x => x.TenantId == t && x.IsActive).OrderBy(x => x.Label).Select(x => new SelectListItem(x.Label + " · " + x.AddressLine, x.Id.ToString())).ToListAsync(ct); }
    private async Task<IReadOnlyList<SelectListItem>> DriverOptions(CancellationToken ct) { var t = TenantId; return await db.Workers.AsNoTracking().Where(x => x.TenantId == t && x.WorkerType == WorkerType.Driver && x.EmploymentStatus == WorkerEmploymentStatus.Active).OrderBy(x => x.FullName).Select(x => new SelectListItem(x.FullName, x.Id.ToString())).ToListAsync(ct); }
    private async Task<IReadOnlyList<SelectListItem>> VehicleOptions(CancellationToken ct) { var t = TenantId; return await db.DistributionVehicleProfiles.AsNoTracking().Where(x => x.TenantId == t && x.IsAvailable).Select(x => new SelectListItem(x.CapacityLitres + " L vehicle", x.Id.ToString())).ToListAsync(ct); }
    private async Task<IReadOnlyList<SelectListItem>> TankOptions(CancellationToken ct) { var t = TenantId; return await db.MilkStorageTanks.AsNoTracking().Where(x => x.TenantId == t && x.IsActive && !x.IsQuarantineOnly && !x.IsUnderMaintenance).Select(x => new SelectListItem(x.TankCode, x.Id.ToString())).ToListAsync(ct); }
    private async Task<IReadOnlyList<SelectListItem>> QuarantineTankOptions(CancellationToken ct) { var t = TenantId; return await db.MilkStorageTanks.AsNoTracking().Where(x => x.TenantId == t && x.IsActive && x.IsQuarantineOnly && !x.IsUnderMaintenance).Select(x => new SelectListItem(x.TankCode, x.Id.ToString())).ToListAsync(ct); }
    private async Task<IReadOnlyList<SelectListItem>> SaleableTankOptions(CancellationToken ct) => await TankOptions(ct);
    private async Task<IReadOnlyList<SelectListItem>> BatchOptions(CancellationToken ct) { var t = TenantId; return await db.MilkBatches.AsNoTracking().Where(x => x.TenantId == t && x.QualityStatus == MilkBatchQualityStatus.Accepted).OrderByDescending(x => x.CreatedAtUtc).Select(x => new SelectListItem(x.BatchNumber, x.Id.ToString())).ToListAsync(ct); }
    private async Task<IReadOnlyList<SelectListItem>> OrderOptions(CancellationToken ct) { var t = TenantId; return await db.CustomerOrders.AsNoTracking().Where(x => x.TenantId == t).OrderByDescending(x => x.DeliveryDate).Select(x => new SelectListItem(x.OrderNumber, x.Id.ToString())).Take(100).ToListAsync(ct); }
    private async Task<IReadOnlyList<SelectListItem>> OrderItemOptions(CancellationToken ct) { var t = TenantId; return await db.CustomerOrderItems.AsNoTracking().Where(x => x.TenantId == t && x.DispatchedQuantityLitres < x.OrderedQuantityLitres).Select(x => new SelectListItem(x.ProductNameSnapshot + " · " + x.OrderedQuantityLitres + " L", x.Id.ToString())).Take(200).ToListAsync(ct); }
    private async Task<IReadOnlyList<SelectListItem>> DispatchItemOptions(CancellationToken ct) { var t = TenantId; return await db.DistributionDispatchItems.AsNoTracking().Where(x => x.TenantId == t).Select(x => new SelectListItem(x.QuantityLitres + " L · " + x.BatchId, x.Id.ToString())).Take(200).ToListAsync(ct); }
    private async Task<IReadOnlyList<SelectListItem>> InTransitDispatchOptions(CancellationToken ct) { var t = TenantId; return await db.DistributionDispatches.AsNoTracking().Where(x => x.TenantId == t && x.Status != DistributionDispatchStatus.Draft && x.Status != DistributionDispatchStatus.Cancelled).Select(x => new SelectListItem(x.DispatchNumber, x.Id.ToString())).Take(100).ToListAsync(ct); }
    private async Task<List<DeliveryConfirmation>> AccessibleDeliveryConfirmations(CancellationToken ct)
    {
        var t = TenantId;
        var query = from confirmation in db.DeliveryConfirmations.AsNoTracking()
            join dispatch in db.DistributionDispatches.AsNoTracking() on new { Id = confirmation.DistributionDispatchId, confirmation.TenantId } equals new { Id = dispatch.Id, dispatch.TenantId }
            join assignment in db.DeliveryRouteAssignments.AsNoTracking() on new { dispatch.RouteAssignmentId, dispatch.TenantId } equals new { RouteAssignmentId = (Guid?)assignment.Id, assignment.TenantId }
            where confirmation.TenantId == t
            select new { confirmation, dispatch, assignment };
        if (!tenantContext.IsOwner && !tenantContext.IsManager)
        {
            var user = tenantContext.UserId;
            var workerId = await db.Workers.AsNoTracking().Where(x => x.TenantId == t && x.ApplicationUserId == user).Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
            if (!workerId.HasValue) return [];
            query = query.Where(x => x.assignment.DriverWorkerId == workerId.Value);
        }
        return await query.OrderByDescending(x => x.confirmation.ConfirmedAtUtc).Take(100).Select(x => x.confirmation).ToListAsync(ct);
    }
    private async Task<IReadOnlyList<SelectListItem>> DeliveryConfirmationOptions(CancellationToken ct)
        => (await AccessibleDeliveryConfirmations(ct)).Select(x => new SelectListItem(x.ConfirmedAtUtc.ToLocalTime().ToString("g"), x.Id.ToString())).ToArray();
    private async Task<IReadOnlyList<SelectListItem>> ReturnItemOptions(CancellationToken ct) { var t = TenantId; return await db.MilkReturnItems.AsNoTracking().Where(x => x.TenantId == t && x.ReleasedQuantityLitres + x.WastedQuantityLitres < x.QuantityLitres).Select(x => new SelectListItem(x.Id.ToString(), x.Id.ToString())).Take(100).ToListAsync(ct); }
    private async Task<IReadOnlyList<SelectListItem>> InvoiceOptions(CancellationToken ct) { var t = TenantId; return await db.CustomerInvoices.AsNoTracking().Where(x => x.TenantId == t && x.Status != CustomerInvoiceStatus.Void).OrderByDescending(x => x.InvoiceDate).Select(x => new SelectListItem(x.InvoiceNumber + " · " + x.TotalAmount, x.Id.ToString())).Take(100).ToListAsync(ct); }
    private async Task<IReadOnlyList<SelectListItem>> UnbilledDeliveryLineOptions(CancellationToken ct) { var t = TenantId; var billed = db.CustomerInvoiceItems.AsNoTracking().Where(x => x.TenantId == t).Select(x => x.DeliveryConfirmationItemId); return await db.DeliveryConfirmationItems.AsNoTracking().Where(x => x.TenantId == t && x.DeliveredQuantityLitres > 0 && !billed.Contains(x.Id)).Select(x => new SelectListItem(x.DeliveredQuantityLitres + " L · " + x.Id, x.Id.ToString())).Take(100).ToListAsync(ct); }

    private async Task<IActionResult> Mutate<T>(Func<Task<T>> work, string message, string returnAction, object? routeValues = null)
    {
        try { _ = await work(); TempData["Status"] = message; return RedirectToAction(returnAction, routeValues); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; return RedirectToAction(returnAction, routeValues); }
    }
}
