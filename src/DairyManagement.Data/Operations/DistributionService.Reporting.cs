using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class DistributionService
{
    public async Task<DistributionReportDetails> GetReportDetailsAsync(DateOnly from, DateOnly to, Guid? centreId, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var reportFrom = from;
        var reportTo = to;
        await RequirePermissionAsync(TenantMilkCollectionPermission.ReportsView, ct);
        if (to < from || to.DayNumber - from.DayNumber >= 366)
            throw new OperationalOperationException("Report range is invalid or exceeds 366 days.");
        if (centreId.HasValue) await EnsureCentreScopeAsync(centreId.Value, ct);

        var dispatches = Db.DistributionDispatches.AsNoTracking().Where(x => x.TenantId == tenant
            && x.DispatchDate >= from && x.DispatchDate <= to
            && x.Status >= DistributionDispatchStatus.Posted && x.Status != DistributionDispatchStatus.Cancelled
            && (!centreId.HasValue || x.CentreId == centreId.Value));
        var dispatchIds = dispatches.Select(x => x.Id);
        var dispatchItems = Db.DistributionDispatchItems.AsNoTracking().Where(x => x.TenantId == tenant
            && dispatchIds.Contains(x.DistributionDispatchId));

        var dailyRows = await (from item in dispatchItems
            join dispatch in dispatches on new { Id = item.DistributionDispatchId, item.TenantId }
                equals new { Id = dispatch.Id, dispatch.TenantId }
            group item by dispatch.DispatchDate into groupRows
            orderby groupRows.Key
            select new { Date = groupRows.Key, Quantity = groupRows.Sum(x => x.QuantityLitres), Records = groupRows.Count() })
            .ToListAsync(ct);
        var daily = dailyRows.Select(x => new DistributionReportLine(x.Date.ToString("yyyy-MM-dd"), x.Quantity, 0m, x.Records)).ToArray();

        var routeRows = await (from line in Db.DeliveryConfirmationItems.AsNoTracking()
            join confirmation in Db.DeliveryConfirmations.AsNoTracking() on new { Id = line.DeliveryConfirmationId, line.TenantId }
                equals new { Id = confirmation.Id, confirmation.TenantId }
            join dispatch in dispatches on new { Id = confirmation.DistributionDispatchId, confirmation.TenantId }
                equals new { Id = dispatch.Id, dispatch.TenantId }
            join route in Db.DeliveryRoutes.AsNoTracking() on new { Id = dispatch.DeliveryRouteId, dispatch.TenantId }
                equals new { Id = route.Id, route.TenantId }
            group line by route.RouteName into groupRows
            select new { Label = groupRows.Key, Quantity = groupRows.Sum(x => x.DeliveredQuantityLitres), Records = groupRows.Count() })
            .OrderByDescending(x => x.Quantity).ToListAsync(ct);
        var routes = routeRows.Select(x => new DistributionReportLine(x.Label, x.Quantity, 0m, x.Records)).ToArray();

        var invoiceLines = from invoice in Db.CustomerInvoices.AsNoTracking()
            join invoiceItem in Db.CustomerInvoiceItems.AsNoTracking() on new { Id = invoice.Id, invoice.TenantId }
                equals new { Id = invoiceItem.CustomerInvoiceId, invoiceItem.TenantId }
            join deliveryLine in Db.DeliveryConfirmationItems.AsNoTracking() on new { Id = invoiceItem.DeliveryConfirmationItemId, invoiceItem.TenantId }
                equals new { Id = deliveryLine.Id, deliveryLine.TenantId }
            join dispatchItem in dispatchItems on new { Id = deliveryLine.DispatchItemId, deliveryLine.TenantId }
                equals new { Id = dispatchItem.Id, dispatchItem.TenantId }
            join dispatch in dispatches on new { Id = dispatchItem.DistributionDispatchId, dispatchItem.TenantId }
                equals new { Id = dispatch.Id, dispatch.TenantId }
            where invoice.TenantId == tenant && invoice.InvoiceDate >= reportFrom && invoice.InvoiceDate <= reportTo && invoice.Status != CustomerInvoiceStatus.Void
            select new { Invoice = invoice, Item = invoiceItem };

        var customerSalesRows = await invoiceLines.GroupBy(x => x.Invoice.CustomerNameSnapshot)
            .Select(groupRows => new { Label = groupRows.Key, Quantity = groupRows.Sum(x => x.Item.QuantityLitres),
                Amount = groupRows.Sum(x => x.Item.LineTotal), Records = groupRows.Count() })
            .OrderByDescending(x => x.Amount).ToListAsync(ct);
        var customerSales = customerSalesRows.Select(x => new DistributionReportLine(x.Label, x.Quantity, x.Amount, x.Records)).ToArray();

        var productSalesRows = await invoiceLines.GroupBy(x => x.Item.ProductNameSnapshot)
            .Select(groupRows => new { Label = groupRows.Key, Quantity = groupRows.Sum(x => x.Item.QuantityLitres),
                Amount = groupRows.Sum(x => x.Item.LineTotal), Records = groupRows.Count() })
            .OrderByDescending(x => x.Amount).ToListAsync(ct);
        var productSales = productSalesRows.Select(x => new DistributionReportLine(x.Label, x.Quantity, x.Amount, x.Records)).ToArray();

        var returnRows = await (from item in Db.MilkReturnItems.AsNoTracking()
            join header in Db.MilkReturns.AsNoTracking() on new { Id = item.MilkReturnId, item.TenantId }
                equals new { Id = header.Id, header.TenantId }
            join dispatch in dispatches on new { Id = header.DistributionDispatchId, header.TenantId }
                equals new { Id = dispatch.Id, dispatch.TenantId }
            group item by header.Reason into groupRows
            select new { Label = groupRows.Key, Quantity = groupRows.Sum(x => x.QuantityLitres), Records = groupRows.Count() })
            .OrderByDescending(x => x.Quantity).ToListAsync(ct);
        var returns = returnRows.Select(x => new DistributionReportLine(x.Label, x.Quantity, 0m, x.Records)).ToArray();

        var returnItemIds = from item in Db.MilkReturnItems.AsNoTracking()
            join header in Db.MilkReturns.AsNoTracking() on new { Id = item.MilkReturnId, item.TenantId }
                equals new { Id = header.Id, header.TenantId }
            where item.TenantId == tenant && dispatchIds.Contains(header.DistributionDispatchId)
            select item.Id;
        var wastageRows = await Db.DistributionWastages.AsNoTracking().Where(x => x.TenantId == tenant
                && x.Status == DistributionWastageStatus.Posted
                && ((x.DispatchItemId.HasValue && dispatchItems.Select(i => i.Id).Contains(x.DispatchItemId.Value))
                    || (x.MilkReturnItemId.HasValue && returnItemIds.Contains(x.MilkReturnItemId.Value))))
            .GroupBy(x => x.Reason)
            .Select(groupRows => new { Label = groupRows.Key, Quantity = groupRows.Sum(x => x.QuantityLitres), Records = groupRows.Count() })
            .OrderByDescending(x => x.Quantity).ToListAsync(ct);
        var wastage = wastageRows.Select(x => new DistributionReportLine(x.Label, x.Quantity, 0m, x.Records)).ToArray();

        var confirmedPayments = Db.CustomerPayments.AsNoTracking().Where(x => x.TenantId == tenant
            && x.BusinessDate >= from && x.BusinessDate <= to && x.Status == CustomerPaymentStatus.Confirmed);
        var paymentRows = centreId.HasValue
            ? await (from payment in confirmedPayments
                join allocation in Db.CustomerPaymentAllocations.AsNoTracking() on new { Id = payment.Id, payment.TenantId }
                    equals new { Id = allocation.CustomerPaymentId, allocation.TenantId }
                where invoiceLines.Select(x => x.Invoice.Id).Distinct().Contains(allocation.CustomerInvoiceId)
                group allocation by payment.Method into groupRows
                select new { Method = groupRows.Key, Amount = groupRows.Sum(x => x.Amount), Records = groupRows.Count() })
                .ToListAsync(ct)
            : await confirmedPayments.GroupBy(x => x.Method)
                .Select(groupRows => new { Method = groupRows.Key, Amount = groupRows.Sum(x => x.Amount), Records = groupRows.Count() })
                .ToListAsync(ct);
        var payments = paymentRows.Select(x => new DistributionReportLine(x.Method.ToString(), 0m, x.Amount, x.Records)).ToArray();

        var centreRows = await (from dispatch in dispatches
            join item in dispatchItems on new { Id = dispatch.Id, dispatch.TenantId }
                equals new { Id = item.DistributionDispatchId, item.TenantId }
            join centre in Db.ChillingCentres.AsNoTracking() on new { Id = dispatch.CentreId, dispatch.TenantId }
                equals new { Id = centre.Id, centre.TenantId }
            group item by centre.CentreName into groupRows
            select new { Label = groupRows.Key, Quantity = groupRows.Sum(x => x.QuantityLitres), Records = groupRows.Count() })
            .OrderByDescending(x => x.Quantity).ToListAsync(ct);
        var centres = centreRows.Select(x => new DistributionReportLine(x.Label, x.Quantity, 0m, x.Records)).ToArray();

        var vehicleRows = await (from dispatch in dispatches
            where dispatch.RouteAssignmentId.HasValue
            join assignment in Db.DeliveryRouteAssignments.AsNoTracking() on new { Id = dispatch.RouteAssignmentId, dispatch.TenantId }
                equals new { Id = (Guid?)assignment.Id, assignment.TenantId }
            join profile in Db.DistributionVehicleProfiles.AsNoTracking() on new { Id = assignment.VehicleProfileId, assignment.TenantId }
                equals new { Id = profile.Id, profile.TenantId }
            join vehicle in Db.ExpenseVehicles.AsNoTracking() on new { Id = profile.ExpenseVehicleId, profile.TenantId }
                equals new { Id = vehicle.Id, vehicle.TenantId }
            join item in dispatchItems on new { Id = dispatch.Id, dispatch.TenantId }
                equals new { Id = item.DistributionDispatchId, item.TenantId }
            group item by vehicle.RegistrationNumber into groupRows
            select new { Label = groupRows.Key, Quantity = groupRows.Sum(x => x.QuantityLitres), Records = groupRows.Count() })
            .OrderByDescending(x => x.Quantity).ToListAsync(ct);
        var vehicles = vehicleRows.Select(x => new DistributionReportLine(x.Label, x.Quantity, 0m, x.Records)).ToList();
        var unassignedDispatchIds = dispatches.Where(x => !x.RouteAssignmentId.HasValue).Select(x => x.Id);
        var unassignedVehicleLitres = await Db.DistributionDispatchItems.Where(x => x.TenantId == tenant
                && unassignedDispatchIds.Contains(x.DistributionDispatchId))
            .SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
        if (unassignedVehicleLitres > 0m) vehicles.Add(new("Unassigned vehicle", unassignedVehicleLitres, 0m, 0));

        var zone = await GetZoneAsync(tenant, ct);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        var customerRows = await Db.DistributionCustomers.AsNoTracking().Where(x => x.TenantId == tenant && x.IsActive)
            .OrderBy(x => x.CustomerName).ToListAsync(ct);
        var outstanding = new List<CustomerOutstandingSummary>(customerRows.Count);
        foreach (var customer in customerRows)
        {
            var (net, committed) = await ExposureComponentsAsync(tenant, customer.Id, ct);
            var overdueIds = await Db.CustomerInvoices.AsNoTracking().Where(x => x.TenantId == tenant
                    && x.CustomerId == customer.Id && x.DueDate < today && x.Status != CustomerInvoiceStatus.Void)
                .Select(x => x.Id).ToListAsync(ct);
            var isOverdue = false;
            foreach (var invoiceId in overdueIds)
            {
                if (await InvoiceBalanceAsync(tenant, invoiceId, ct) > 0m) { isOverdue = true; break; }
            }
            outstanding.Add(new(customer.Id, customer.CustomerCode, customer.CustomerName, customer.CreditLimit,
                Math.Max(0m, net), RoundMoney(committed), RoundMoney(customer.CreditLimit - net - committed), isOverdue));
        }

        var overdueCandidates = await Db.CustomerInvoices.AsNoTracking().Where(x => x.TenantId == tenant
                && x.DueDate < today && x.Status != CustomerInvoiceStatus.Void)
            .OrderBy(x => x.DueDate).ThenBy(x => x.InvoiceNumber).Take(100)
            .Select(x => new { x.Id, x.InvoiceNumber, x.CustomerNameSnapshot, x.InvoiceDate, x.DueDate, x.TotalAmount, x.PaidAmount, x.Status })
            .ToListAsync(ct);
        var overdue = new List<CustomerInvoiceSummary>(overdueCandidates.Count);
        foreach (var row in overdueCandidates)
        {
            if (await InvoiceBalanceAsync(tenant, row.Id, ct) > 0m)
                overdue.Add(new(row.Id, row.InvoiceNumber, row.CustomerNameSnapshot, row.InvoiceDate, row.DueDate,
                    row.TotalAmount, row.PaidAmount, row.Status));
        }

        return new(from, to, daily, routes, customerSales, productSales, returns, wastage, payments, centres, vehicles,
            outstanding, overdue,
            "Gross margin is not shown because dispatch costs are not reconciled to source batches. No estimated profit is presented.");
    }
}
