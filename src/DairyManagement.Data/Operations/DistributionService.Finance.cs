using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace DairyManagement.Data.Operations;

public sealed partial class DistributionService
{
    private async Task<decimal> InvoiceBalanceAsync(Guid tenant, Guid invoiceId, CancellationToken ct) =>
        await Db.CustomerReceivableLedger.Where(x => x.TenantId == tenant && x.CustomerInvoiceId == invoiceId)
            .SumAsync(x => (decimal?)(x.DebitAmount - x.CreditAmount), ct) ?? 0m;

    private async Task RefreshInvoiceStatusAsync(Guid tenant, CustomerInvoice invoice, decimal outstandingAfterChange, CancellationToken ct, decimal unpersistedCredit = 0m)
    {
        var credited = await Db.CustomerCreditNotes.Where(x => x.TenantId == tenant && x.CustomerInvoiceId == invoice.Id)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        credited += unpersistedCredit;
        invoice.Status = outstandingAfterChange <= 0
            ? credited >= invoice.TotalAmount ? CustomerInvoiceStatus.Credited : CustomerInvoiceStatus.Paid
            : credited > 0 ? CustomerInvoiceStatus.PartiallyCredited
            : invoice.PaidAmount > 0 ? CustomerInvoiceStatus.PartiallyPaid : CustomerInvoiceStatus.Posted;
    }

    private void AddReceivable(Guid tenant, Guid customerId, Guid? invoiceId, ReceivableEntryKind kind,
        string sourceType, Guid sourceId, decimal debit, decimal credit, DateOnly date, string actor)
    {
        if (debit < 0 || credit < 0 || (debit == 0) == (credit == 0)) throw new InvalidOperationException("Receivable entry must have exactly one positive side.");
        Db.CustomerReceivableLedger.Add(new CustomerReceivableLedger { TenantId = tenant, CustomerId = customerId,
            CustomerInvoiceId = invoiceId, Kind = kind, SourceType = sourceType, SourceId = sourceId,
            DebitAmount = RoundMoney(debit), CreditAmount = RoundMoney(credit), BusinessDate = date, PostedAtUtc = DateTimeOffset.UtcNow,
            PostedBy = actor, IdempotencyKey = Guid.NewGuid() });
    }

    private async Task ApplyPaymentAsync(Guid tenant, CustomerPayment payment,
        IReadOnlyList<CustomerPaymentAllocationRequest> allocations, string actor, CancellationToken ct)
    {
        if (allocations.Select(x => x.InvoiceId).Distinct().Count() != allocations.Count || allocations.Any(x => x.Amount <= 0))
            throw new OperationalOperationException("Payment allocations must have unique invoices and positive amounts.");
        var allocated = 0m;
        foreach (var allocation in allocations)
        {
            var invoice = await Db.CustomerInvoices.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == allocation.InvoiceId
                && x.CustomerId == payment.CustomerId, ct) ?? throw new OperationalOperationException("An allocated invoice does not belong to this customer.");
            var balance = await InvoiceBalanceAsync(tenant, invoice.Id, ct);
            if (allocation.Amount > balance) throw new OperationalOperationException($"Allocation exceeds invoice {invoice.InvoiceNumber} outstanding amount {balance:0.00}.", isConflict: true);
            var row = new CustomerPaymentAllocation { TenantId = tenant, CustomerPaymentId = payment.Id, CustomerInvoiceId = invoice.Id, Amount = RoundMoney(allocation.Amount), AllocatedBy = actor };
            Db.CustomerPaymentAllocations.Add(row); invoice.PaidAmount = RoundMoney(invoice.PaidAmount + allocation.Amount);
            AddReceivable(tenant, payment.CustomerId, invoice.Id, ReceivableEntryKind.Payment, nameof(CustomerPayment), payment.Id,
                0, allocation.Amount, payment.BusinessDate, actor); allocated += allocation.Amount;
            await RefreshInvoiceStatusAsync(tenant, invoice, RoundMoney(balance - allocation.Amount), ct);
        }
        if (allocated > payment.Amount) throw new OperationalOperationException("Allocated amount cannot exceed the payment amount.");
        var unapplied = RoundMoney(payment.Amount - allocated);
        if (unapplied > 0) AddReceivable(tenant, payment.CustomerId, null, ReceivableEntryKind.Payment,
            nameof(CustomerPayment), payment.Id, 0, unapplied, payment.BusinessDate, actor);
        payment.Status = CustomerPaymentStatus.Confirmed; payment.ConfirmedBy = actor; payment.ConfirmedAtUtc = DateTimeOffset.UtcNow;
    }

    public async Task<CustomerInvoice> CreateInvoiceAsync(InvoiceRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = RequireTenantId(); var actor = RequireUserId();
        await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionCreateInvoices, ct);
        if (request.IdempotencyKey == Guid.Empty || request.Items is null || request.Items.Count == 0
            || request.Items.Select(x => x.DeliveryConfirmationItemId).Distinct().Count() != request.Items.Count) throw new OperationalOperationException("Invoice requires unique delivered lines and an idempotency key.");
        var replay = await Db.CustomerInvoices.SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct); if (replay is not null) return replay;
        if (request.Items.Any(x => x.DiscountAmount < 0)) throw new OperationalOperationException("Discount cannot be negative.");
        if (request.Items.Any(x => x.DiscountAmount > 0) && string.IsNullOrWhiteSpace(request.Reason)) throw new OperationalOperationException("Discounted invoice requires a reason.");
        var deliveryRows = new List<(DeliveryConfirmationItem Line, DeliveryConfirmation Confirmation, DistributionDispatch Dispatch, DistributionDispatchItem DispatchItem, CustomerOrderItem OrderItem, MilkProduct Product)>();
        foreach (var item in request.Items)
        {
            var line = await Db.DeliveryConfirmationItems.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == item.DeliveryConfirmationItemId, ct)
                ?? throw new OperationalOperationException("Delivered invoice line not found.");
            if (line.DeliveredQuantityLitres <= 0) throw new OperationalOperationException("An invoice can include only positive confirmed delivered quantities.");
            if (await Db.CustomerInvoiceItems.AnyAsync(x => x.TenantId == tenant && x.DeliveryConfirmationItemId == line.Id, ct)) throw new OperationalOperationException("A delivery confirmation line can be invoiced only once.", isConflict: true);
            var confirmation = await Db.DeliveryConfirmations.SingleAsync(x => x.TenantId == tenant && x.Id == line.DeliveryConfirmationId, ct);
            var dispatch = await Db.DistributionDispatches.SingleAsync(x => x.TenantId == tenant && x.Id == confirmation.DistributionDispatchId, ct);
            var dispatchItem = await Db.DistributionDispatchItems.SingleAsync(x => x.TenantId == tenant && x.Id == line.DispatchItemId, ct);
            var orderItem = await Db.CustomerOrderItems.SingleAsync(x => x.TenantId == tenant && x.Id == dispatchItem.CustomerOrderItemId, ct);
            var product = await Db.MilkProducts.SingleAsync(x => x.TenantId == tenant && x.Id == orderItem.ProductId, ct);
            deliveryRows.Add((line, confirmation, dispatch, dispatchItem, orderItem, product));
        }
        var customerId = deliveryRows[0].Confirmation.CustomerId;
        if (deliveryRows.Any(x => x.Confirmation.CustomerId != customerId) || customerId != request.CustomerId) throw new OperationalOperationException("An invoice may contain deliveries for one customer only.");
        var customer = await CustomerAsync(tenant, request.CustomerId, ct);
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var invoice = new CustomerInvoice { TenantId = tenant, InvoiceNumber = $"INV-{DateTimeOffset.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..24].ToUpperInvariant(),
            CustomerId = customer.Id, InvoiceDate = request.InvoiceDate, DueDate = request.InvoiceDate.AddDays(customer.PaymentTermsDays),
            CustomerNameSnapshot = customer.CustomerName, CustomerTaxRegistrationSnapshot = customer.TaxRegistrationNumber,
            BillingAddressSnapshot = deliveryRows[0].Confirmation.AddressId == Guid.Empty ? customer.BillingAddress ?? "" :
                await Db.DistributionCustomerAddresses.Where(x => x.TenantId == tenant && x.Id == deliveryRows[0].Confirmation.AddressId).Select(x => x.AddressLine).SingleAsync(ct),
            CreatedBy = actor, IdempotencyKey = request.IdempotencyKey };
        Db.CustomerInvoices.Add(invoice);
        foreach (var entry in deliveryRows)
        {
            var itemRequest = request.Items.Single(x => x.DeliveryConfirmationItemId == entry.Line.Id);
            var rate = entry.OrderItem.RateSnapshot; if (rate <= 0) throw new OperationalOperationException("Delivery line has no confirmed selling-rate snapshot.");
            var gross = RoundMoney(entry.Line.DeliveredQuantityLitres * rate);
            if (itemRequest.DiscountAmount > gross) throw new OperationalOperationException("Line discount cannot exceed the delivered line value.");
            var taxRule = await Db.DistributionTaxRules.AsNoTracking().Where(x => x.TenantId == tenant && x.ProductId == entry.Product.Id
                && x.Status == DistributionTaxRuleStatus.Approved && x.EffectiveFrom <= request.InvoiceDate && (!x.EffectiveTo.HasValue || x.EffectiveTo > request.InvoiceDate))
                .OrderByDescending(x => x.EffectiveFrom).FirstOrDefaultAsync(ct)
                ?? throw new OperationalOperationException($"No approved tax treatment is configured for product {entry.Product.ProductName} on {request.InvoiceDate}. Set up a verified tax rule before invoicing.");
            var components = await Db.DistributionTaxRuleComponents.AsNoTracking().Where(x => x.TenantId == tenant && x.DistributionTaxRuleId == taxRule.Id).OrderBy(x => x.SortOrder).ToListAsync(ct);
            if (!taxRule.IsTaxExempt && components.Count == 0) throw new OperationalOperationException("Approved taxable rule has no tax components.");
            var taxable = RoundMoney(gross - itemRequest.DiscountAmount); var taxes = components.Select(c => (Component: c, Amount: RoundMoney(taxable * c.RatePercent / 100m))).ToArray();
            var tax = taxes.Sum(x => x.Amount); var lineTotal = RoundMoney(taxable + tax);
            invoice.Subtotal += gross; invoice.DiscountAmount += itemRequest.DiscountAmount; invoice.TaxAmount += tax; invoice.TotalAmount += lineTotal;
            var invoiceItem = new CustomerInvoiceItem { TenantId = tenant, CustomerInvoiceId = invoice.Id, ProductId = entry.Product.Id,
                DeliveryConfirmationItemId = entry.Line.Id, ProductNameSnapshot = entry.Product.ProductName, QuantityLitres = entry.Line.DeliveredQuantityLitres,
                UnitRate = rate, DiscountAmount = itemRequest.DiscountAmount, TaxCodeSnapshot = taxRule.TaxCode,
                TaxRatePercentSnapshot = taxes.Sum(x => x.Component.RatePercent), TaxAmount = tax, LineTotal = lineTotal };
            Db.CustomerInvoiceItems.Add(invoiceItem);
            foreach (var component in taxes) Db.CustomerInvoiceItemTaxComponents.Add(new CustomerInvoiceItemTaxComponent { TenantId = tenant,
                CustomerInvoiceItemId = invoiceItem.Id, ComponentCodeSnapshot = component.Component.ComponentCode,
                RatePercentSnapshot = component.Component.RatePercent, Amount = component.Amount });
        }
        invoice.Subtotal = RoundMoney(invoice.Subtotal); invoice.DiscountAmount = RoundMoney(invoice.DiscountAmount); invoice.TaxAmount = RoundMoney(invoice.TaxAmount); invoice.TotalAmount = RoundMoney(invoice.TotalAmount);
        AddReceivable(tenant, customer.Id, invoice.Id, ReceivableEntryKind.Invoice, nameof(CustomerInvoice), invoice.Id,
            invoice.TotalAmount, 0, invoice.InvoiceDate, actor);
        AddAudit(tenant, nameof(CustomerInvoice), invoice.Id, "CustomerInvoicePosted", actor,
            $"{invoice.InvoiceNumber}; customer={customer.CustomerCode}; total={invoice.TotalAmount:0.00}; tax={invoice.TaxAmount:0.00}; discount reason={CleanOptional(request.Reason)}.");
        try { await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); } catch (DbUpdateException exception) when (exception.InnerException is not null)
        { throw new OperationalOperationException("Invoice posting conflicted with another request; refresh the invoice list and retry.", isConflict: true); }
        return invoice;
    }

    public async Task<CustomerCreditNote> CreateCreditNoteAsync(CustomerCreditNoteRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionCreateInvoices, ct);
        if (request.Amount <= 0 || request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("Credit note amount must be positive and idempotency key is required.");
        var replay = await Db.CustomerCreditNotes.SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct); if (replay is not null) return replay;
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var invoice = await Db.CustomerInvoices.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.InvoiceId, ct) ?? throw new OperationalOperationException("Invoice not found.");
        var alreadyCredited = await Db.CustomerCreditNotes.Where(x => x.TenantId == tenant && x.CustomerInvoiceId == invoice.Id).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        if (alreadyCredited + request.Amount > invoice.TotalAmount) throw new OperationalOperationException("Credit note cannot exceed the remaining invoice value.");
        var row = new CustomerCreditNote { TenantId = tenant, CreditNoteNumber = $"CRN-{DateTimeOffset.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..24].ToUpperInvariant(),
            CustomerInvoiceId = invoice.Id, Amount = RoundMoney(request.Amount), Reason = Normalize(request.Reason, 500, "Credit note reason"), IdempotencyKey = request.IdempotencyKey,
            CreatedBy = actor, CreatedAtUtc = DateTimeOffset.UtcNow };
        Db.CustomerCreditNotes.Add(row); AddReceivable(tenant, invoice.CustomerId, invoice.Id, ReceivableEntryKind.CreditNote, nameof(CustomerCreditNote), row.Id,
            0, row.Amount, invoice.InvoiceDate, actor);
        var balanceBefore = await InvoiceBalanceAsync(tenant, invoice.Id, ct);
        await RefreshInvoiceStatusAsync(tenant, invoice, RoundMoney(balanceBefore - row.Amount), ct, row.Amount);
        AddAudit(tenant, nameof(CustomerCreditNote), row.Id, "CustomerCreditNotePosted", actor, $"invoice={invoice.InvoiceNumber}; amount={row.Amount:0.00}; {row.Reason}.");
        await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return row;
    }

    public async Task<CustomerPayment> RecordPaymentAsync(CustomerPaymentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionRecordPayments, ct);
        if (!Enum.IsDefined(request.Method) || request.Amount <= 0 || request.IdempotencyKey == Guid.Empty) throw new OperationalOperationException("Payment method, amount, or idempotency key is invalid.");
        var replay = await Db.CustomerPayments.SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == request.IdempotencyKey, ct); if (replay is not null) return replay;
        var customer = await CustomerAsync(tenant, request.CustomerId, ct); var allocations = request.Allocations ?? [];
        if (allocations.Sum(x => x.Amount) > request.Amount || allocations.Any(x => x.Amount <= 0)) throw new OperationalOperationException("Payment allocation cannot exceed payment amount and must be positive.");
        if (request.Method == CustomerPaymentMethod.Bank && allocations.Count > 0) throw new OperationalOperationException("Record bank receipt first; assign invoice allocations after bank confirmation.");
        var row = new CustomerPayment { TenantId = tenant, PaymentNumber = $"PAY-{DateTimeOffset.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..24].ToUpperInvariant(),
            CustomerId = customer.Id, Method = request.Method, Status = request.Method == CustomerPaymentMethod.Bank ? CustomerPaymentStatus.PendingConfirmation : CustomerPaymentStatus.Confirmed,
            Amount = RoundMoney(request.Amount), BusinessDate = request.BusinessDate, Reference = CleanOptional(request.Reference), IdempotencyKey = request.IdempotencyKey,
            RecordedBy = actor, ConfirmedBy = request.Method == CustomerPaymentMethod.Bank ? null : actor, ConfirmedAtUtc = request.Method == CustomerPaymentMethod.Bank ? null : DateTimeOffset.UtcNow };
        if (row.Method == CustomerPaymentMethod.Bank && string.IsNullOrWhiteSpace(row.Reference)) throw new OperationalOperationException("Bank payment reference is required before reconciliation.");
        Db.CustomerPayments.Add(row);
        if (row.Status == CustomerPaymentStatus.Confirmed) await ApplyPaymentAsync(tenant, row, allocations, actor, ct);
        AddAudit(tenant, nameof(CustomerPayment), row.Id, row.Status == CustomerPaymentStatus.Confirmed ? "CustomerPaymentPosted" : "CustomerBankReceiptPending", actor,
            $"customer={customer.CustomerCode}; method={row.Method}; amount={row.Amount:0.00}; reference={row.Reference ?? "pending"}.");
        await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<CustomerPayment> ConfirmBankPaymentAsync(Guid paymentId, string reference,
        IReadOnlyList<CustomerPaymentAllocationRequest> allocations, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionRecordPayments, ct);
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var payment = await Db.CustomerPayments.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == paymentId, ct) ?? throw new OperationalOperationException("Payment not found.");
        if (payment.Status == CustomerPaymentStatus.Confirmed) return payment;
        if (payment.Method != CustomerPaymentMethod.Bank || payment.Status != CustomerPaymentStatus.PendingConfirmation) throw new OperationalOperationException("Only a pending bank receipt can be confirmed.");
        payment.Reference = Normalize(reference, 120, "Bank reference"); await ApplyPaymentAsync(tenant, payment, allocations ?? [], actor, ct);
        AddAudit(tenant, nameof(CustomerPayment), payment.Id, "CustomerBankReceiptConfirmed", actor, $"reference={payment.Reference}; amount={payment.Amount:0.00}.");
        await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return payment;
    }

    public async Task<CustomerPaymentReversal> ReversePaymentAsync(Guid paymentId, decimal amount, string reason, Guid idempotencyKey, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionRecordPayments, ct);
        if (amount <= 0 || idempotencyKey == Guid.Empty) throw new OperationalOperationException("Reversal amount and idempotency key must be positive.");
        var replay = await Db.CustomerPaymentReversals.SingleOrDefaultAsync(x => x.TenantId == tenant && x.IdempotencyKey == idempotencyKey, ct); if (replay is not null) return replay;
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var payment = await Db.CustomerPayments.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == paymentId, ct) ?? throw new OperationalOperationException("Payment not found.");
        if (payment.Status != CustomerPaymentStatus.Confirmed) throw new OperationalOperationException("Only confirmed customer payments can be reversed.");
        var prior = await Db.CustomerPaymentReversals.Where(x => x.TenantId == tenant && x.CustomerPaymentId == payment.Id).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        if (prior + amount > payment.Amount) throw new OperationalOperationException("Cumulative reversal cannot exceed confirmed payment amount.");
        var reversal = new CustomerPaymentReversal { TenantId = tenant, CustomerPaymentId = payment.Id, Amount = RoundMoney(amount),
            Reason = Normalize(reason, 500, "Reversal reason"), ApprovedBy = actor, ApprovedAtUtc = DateTimeOffset.UtcNow, IdempotencyKey = idempotencyKey };
        Db.CustomerPaymentReversals.Add(reversal);
        var allocs = await Db.CustomerPaymentAllocations.Where(x => x.TenantId == tenant && x.CustomerPaymentId == payment.Id).OrderBy(x => x.AllocatedAtUtc).ToListAsync(ct);
        var reversalByInvoice = await Db.CustomerPaymentReversalAllocations.Where(x => x.TenantId == tenant)
            .Join(Db.CustomerPaymentReversals, a => new { Id = a.CustomerPaymentReversalId, a.TenantId }, r => new { Id = r.Id, r.TenantId }, (a, r) => new { a, r.CustomerPaymentId })
            .Where(x => x.CustomerPaymentId == payment.Id).GroupBy(x => x.a.CustomerInvoiceId).Select(g => new { Id = g.Key, Amount = g.Sum(x => x.a.Amount) }).ToDictionaryAsync(x => x.Id, x => x.Amount, ct);
        var remaining = reversal.Amount;
        foreach (var allocation in allocs)
        {
            var openAllocated = allocation.Amount - reversalByInvoice.GetValueOrDefault(allocation.CustomerInvoiceId);
            var take = Math.Min(openAllocated, remaining); if (take <= 0) continue;
            Db.CustomerPaymentReversalAllocations.Add(new CustomerPaymentReversalAllocation { TenantId = tenant, CustomerPaymentReversalId = reversal.Id, CustomerInvoiceId = allocation.CustomerInvoiceId, Amount = take });
            var invoice = await Db.CustomerInvoices.SingleAsync(x => x.TenantId == tenant && x.Id == allocation.CustomerInvoiceId, ct);
            invoice.PaidAmount = Math.Max(0m, RoundMoney(invoice.PaidAmount - take));
            var balance = await InvoiceBalanceAsync(tenant, invoice.Id, ct);
            await RefreshInvoiceStatusAsync(tenant, invoice, RoundMoney(balance + take), ct);
            AddReceivable(tenant, payment.CustomerId, invoice.Id, ReceivableEntryKind.PaymentReversal, nameof(CustomerPaymentReversal), reversal.Id, take, 0, payment.BusinessDate, actor);
            remaining -= take;
        }
        if (remaining > 0) AddReceivable(tenant, payment.CustomerId, null, ReceivableEntryKind.PaymentReversal,
            nameof(CustomerPaymentReversal), reversal.Id, remaining, 0, payment.BusinessDate, actor);
        if (prior + reversal.Amount == payment.Amount) payment.Status = CustomerPaymentStatus.Reversed;
        AddAudit(tenant, nameof(CustomerPaymentReversal), reversal.Id, "CustomerPaymentReversed", actor, $"payment={payment.PaymentNumber}; amount={reversal.Amount:0.00}; {reversal.Reason}.");
        await RecordSecuritySignalAsync("Payment.Reversed", tenant, actor, SecuritySeverity.High, actor, ct);
        await Db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return reversal;
    }

    public async Task<CustomerCreditOverride> OverrideCreditAsync(CustomerCreditOverrideRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionOverrideCredit, ct);
        var order = await Db.CustomerOrders.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.OrderId && x.CustomerId == request.CustomerId, ct) ?? throw new OperationalOperationException("Customer order not found.");
        if (order.Status is not (CustomerOrderStatus.Draft or CustomerOrderStatus.Confirmed)) throw new OperationalOperationException("Credit can be overridden only before dispatch begins.");
        var prior = await Db.CustomerCreditOverrides.SingleOrDefaultAsync(x => x.TenantId == tenant && x.CustomerOrderId == order.Id, ct); if (prior is not null) return prior;
        var customer = await CustomerAsync(tenant, order.CustomerId, ct); var (net, committed) = await ExposureComponentsAsync(tenant, customer.Id, ct);
        var items = await Db.CustomerOrderItems.Where(x => x.TenantId == tenant && x.CustomerOrderId == order.Id).ToListAsync(ct); var requested = 0m;
        foreach (var item in items)
        {
            var rate = item.RateSnapshot > 0 ? item.RateSnapshot : (await ResolveRateAsync(tenant, customer.Id, item.ProductId, order.DeliveryDate, ct))?.RatePerLitre ?? 0m;
            if (rate <= 0) throw new OperationalOperationException("Approved selling rate is required before credit override.");
            requested += RoundMoney((item.OrderedQuantityLitres - item.DeliveredQuantityLitres - item.ReturnedQuantityLitres) * rate);
        }
        var row = new CustomerCreditOverride { TenantId = tenant, CustomerId = customer.Id, CustomerOrderId = order.Id,
            CreditLimitSnapshot = customer.CreditLimit, CurrentExposureSnapshot = RoundMoney(net + committed),
            RequestedExposureSnapshot = RoundMoney(net + committed + requested), Reason = Normalize(request.Reason, 500, "Credit override reason"),
            ApprovedBy = actor, ApprovedAtUtc = DateTimeOffset.UtcNow };
        Db.CustomerCreditOverrides.Add(row); AddAudit(tenant, nameof(CustomerCreditOverride), row.Id, "CreditLimitOverridden", actor,
            $"customer={customer.CustomerCode}; limit={row.CreditLimitSnapshot:0.00}; before={row.CurrentExposureSnapshot:0.00}; after={row.RequestedExposureSnapshot:0.00}; {row.Reason}.");
        await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<IReadOnlyList<CustomerInvoiceSummary>> SearchInvoicesAsync(Guid? customerId, bool overdueOnly, int page, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionView, ct); page = Math.Max(1, page);
        var zone = await GetZoneAsync(tenant, ct); var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        var query = Db.CustomerInvoices.AsNoTracking().Where(x => x.TenantId == tenant && x.Status != CustomerInvoiceStatus.Void);
        if (customerId.HasValue) query = query.Where(x => x.CustomerId == customerId.Value);
        if (overdueOnly) query = query.Where(x => x.DueDate < today && x.Status != CustomerInvoiceStatus.Paid && x.Status != CustomerInvoiceStatus.Credited);
        var rows = await query.OrderByDescending(x => x.InvoiceDate).ThenBy(x => x.InvoiceNumber).Skip((page - 1) * 50).Take(50).ToListAsync(ct);
        var result = new List<CustomerInvoiceSummary>();
        foreach (var row in rows)
        {
            var customer = await Db.DistributionCustomers.Where(x => x.TenantId == tenant && x.Id == row.CustomerId).Select(x => x.CustomerName).SingleAsync(ct);
            result.Add(new(row.Id, row.InvoiceNumber, customer, row.InvoiceDate, row.DueDate, row.TotalAmount, row.PaidAmount, row.Status));
        }
        return result;
    }

    public async Task<IReadOnlyList<CustomerOutstandingSummary>> GetOutstandingAsync(CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionView, ct);
        var zone = await GetZoneAsync(tenant, ct); var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        var customers = await Db.DistributionCustomers.AsNoTracking().Where(x => x.TenantId == tenant && x.IsActive).OrderBy(x => x.CustomerName).ToListAsync(ct);
        var result = new List<CustomerOutstandingSummary>();
        foreach (var customer in customers)
        {
            var (net, committed) = await ExposureComponentsAsync(tenant, customer.Id, ct); var open = await Db.CustomerReceivableLedger.Where(x => x.TenantId == tenant && x.CustomerId == customer.Id)
                .SumAsync(x => (decimal?)(x.DebitAmount - x.CreditAmount), ct) ?? 0m;
            var overdue = false;
            var invoices = await Db.CustomerInvoices.Where(x => x.TenantId == tenant && x.CustomerId == customer.Id && x.DueDate < today).Select(x => x.Id).ToListAsync(ct);
            foreach (var invoiceId in invoices) if (await InvoiceBalanceAsync(tenant, invoiceId, ct) > 0) { overdue = true; break; }
            result.Add(new(customer.Id, customer.CustomerCode, customer.CustomerName, customer.CreditLimit, Math.Max(0m, open), RoundMoney(committed),
                RoundMoney(customer.CreditLimit - open - committed), overdue));
        }
        return result;
    }

    public async Task<DistributionReportSummary> GetReportSummaryAsync(DateOnly from, DateOnly to, Guid? centreId, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.ReportsView, ct);
        if (to < from || to.DayNumber - from.DayNumber >= 366) throw new OperationalOperationException("Report range is invalid or exceeds 366 days.");
        if (centreId.HasValue) await EnsureCentreScopeAsync(centreId.Value, ct);
        var dispatches = Db.DistributionDispatches.AsNoTracking().Where(x => x.TenantId == tenant && x.DispatchDate >= from && x.DispatchDate <= to
            && x.Status >= DistributionDispatchStatus.Posted && x.Status != DistributionDispatchStatus.Cancelled
            && (centreId == null || x.CentreId == centreId));
        var dispatchIds = dispatches.Select(x => x.Id);
        var dispatched = await Db.DistributionDispatchItems.Where(x => x.TenantId == tenant && dispatchIds.Contains(x.DistributionDispatchId)).SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
        var delivered = await (from line in Db.DeliveryConfirmationItems.AsNoTracking()
            join confirmation in Db.DeliveryConfirmations.AsNoTracking() on new { Id = line.DeliveryConfirmationId, line.TenantId } equals new { Id = confirmation.Id, confirmation.TenantId }
            join d in dispatches on new { Id = confirmation.DistributionDispatchId, confirmation.TenantId } equals new { Id = d.Id, d.TenantId }
            select (decimal?)line.DeliveredQuantityLitres).SumAsync(ct) ?? 0m;
        var returned = await Db.MilkReturns.Where(x => x.TenantId == tenant
                && x.DistributionDispatchId != Guid.Empty && dispatchIds.Contains(x.DistributionDispatchId))
            .Join(Db.MilkReturnItems, h => new { Id = h.Id, h.TenantId }, i => new { Id = i.MilkReturnId, i.TenantId }, (h, i) => i)
            .SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
        var dispatchItemIds = Db.DistributionDispatchItems.AsNoTracking().Where(x => x.TenantId == tenant && dispatchIds.Contains(x.DistributionDispatchId)).Select(x => x.Id);
        var returnItemIds = from item in Db.MilkReturnItems.AsNoTracking()
            join header in Db.MilkReturns.AsNoTracking() on new { Id = item.MilkReturnId, item.TenantId } equals new { Id = header.Id, header.TenantId }
            where item.TenantId == tenant && dispatchIds.Contains(header.DistributionDispatchId)
            select item.Id;
        var wastage = await Db.DistributionWastages.Where(x => x.TenantId == tenant && x.Status == DistributionWastageStatus.Posted
                && ((x.DispatchItemId.HasValue && dispatchItemIds.Contains(x.DispatchItemId.Value))
                    || (x.MilkReturnItemId.HasValue && returnItemIds.Contains(x.MilkReturnItemId.Value))))
            .SumAsync(x => (decimal?)x.QuantityLitres, ct) ?? 0m;
        var invoices = Db.CustomerInvoices.AsNoTracking().Where(x => x.TenantId == tenant && x.InvoiceDate >= from && x.InvoiceDate <= to
            && x.Status != CustomerInvoiceStatus.Void);
        var reportInvoiceIds = from invoice in invoices
            join invoiceItem in Db.CustomerInvoiceItems.AsNoTracking() on new { Id = invoice.Id, invoice.TenantId }
                equals new { Id = invoiceItem.CustomerInvoiceId, invoiceItem.TenantId }
            join deliveryLine in Db.DeliveryConfirmationItems.AsNoTracking() on new { Id = invoiceItem.DeliveryConfirmationItemId, invoiceItem.TenantId }
                equals new { Id = deliveryLine.Id, deliveryLine.TenantId }
            join dispatchItem in Db.DistributionDispatchItems.AsNoTracking() on new { Id = deliveryLine.DispatchItemId, deliveryLine.TenantId }
                equals new { Id = dispatchItem.Id, dispatchItem.TenantId }
            join dispatch in dispatches on new { Id = dispatchItem.DistributionDispatchId, dispatchItem.TenantId }
                equals new { Id = dispatch.Id, dispatch.TenantId }
            select invoice.Id;
        var centreInvoiceLineAmounts = from invoice in invoices
            join invoiceItem in Db.CustomerInvoiceItems.AsNoTracking() on new { Id = invoice.Id, invoice.TenantId }
                equals new { Id = invoiceItem.CustomerInvoiceId, invoiceItem.TenantId }
            join deliveryLine in Db.DeliveryConfirmationItems.AsNoTracking() on new { Id = invoiceItem.DeliveryConfirmationItemId, invoiceItem.TenantId }
                equals new { Id = deliveryLine.Id, deliveryLine.TenantId }
            join dispatchItem in Db.DistributionDispatchItems.AsNoTracking() on new { Id = deliveryLine.DispatchItemId, deliveryLine.TenantId }
                equals new { Id = dispatchItem.Id, dispatchItem.TenantId }
            join dispatch in dispatches on new { Id = dispatchItem.DistributionDispatchId, dispatchItem.TenantId }
                equals new { Id = dispatch.Id, dispatch.TenantId }
            select invoiceItem.LineTotal;
        var sales = centreId.HasValue
            ? await centreInvoiceLineAmounts.SumAsync(x => (decimal?)x, ct) ?? 0m
            : await invoices.SumAsync(x => (decimal?)x.TotalAmount, ct) ?? 0m;
        var payments = Db.CustomerPayments.AsNoTracking().Where(x => x.TenantId == tenant && x.BusinessDate >= from
            && x.BusinessDate <= to && x.Status == CustomerPaymentStatus.Confirmed);
        var receipts = centreId.HasValue
            ? await (from payment in payments
                join allocation in Db.CustomerPaymentAllocations.AsNoTracking() on new { Id = payment.Id, payment.TenantId }
                    equals new { Id = allocation.CustomerPaymentId, allocation.TenantId }
                where reportInvoiceIds.Contains(allocation.CustomerInvoiceId)
                select (decimal?)allocation.Amount).SumAsync(ct) ?? 0m
            : await payments.SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var outstanding = await Db.CustomerReceivableLedger.Where(x => x.TenantId == tenant).SumAsync(x => (decimal?)(x.DebitAmount - x.CreditAmount), ct) ?? 0m;
        var open = await dispatches.CountAsync(x => x.Status != DistributionDispatchStatus.Reconciled && x.Status != DistributionDispatchStatus.Cancelled, ct);
        return new(from, to, dispatched, delivered, returned, wastage, sales, receipts, Math.Max(0m, outstanding), open);
    }

    public async Task<TenantDistributionSettings> SaveSettingsAsync(DistributionSettingsRequest request, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionManageCustomers, ct);
        try { _ = TimeZoneInfo.FindSystemTimeZoneById(request.TimeZoneId); } catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException) { throw new OperationalOperationException("Choose a valid time zone."); }
        if (request.ReservationExpiryHours is < 1 or > 168 || request.ProofRetentionDays is < 1 or > 3650) throw new OperationalOperationException("Reservation expiry or proof retention is outside supported limits.");
        var row = await Db.TenantDistributionSettings.SingleOrDefaultAsync(x => x.TenantId == tenant, ct);
        if (row is null) { row = new TenantDistributionSettings { TenantId = tenant, TimeZoneId = request.TimeZoneId }; Db.TenantDistributionSettings.Add(row); }
        row.TimeZoneId = request.TimeZoneId; row.ReservationExpiryHours = request.ReservationExpiryHours; row.ProofRetentionDays = request.ProofRetentionDays; row.UpdatedAtUtc = DateTimeOffset.UtcNow; row.UpdatedBy = actor;
        AddAudit(tenant, nameof(TenantDistributionSettings), tenant, "DistributionSettingsUpdated", actor, $"timezone={row.TimeZoneId}; reservationHours={row.ReservationExpiryHours}; proofRetentionDays={row.ProofRetentionDays}.");
        await Db.SaveChangesAsync(ct); return row;
    }

    public async Task<DeliveryProof> AddDeliveryProofAsync(Guid confirmationId, string contentType, byte[] content, CancellationToken ct)
    {
        var tenant = RequireTenantId(); var actor = RequireUserId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionConfirmDelivery, ct);
        if (content is null || content.Length is 0 or > 10_485_760) throw new OperationalOperationException("Delivery proof must be between 1 byte and 10 MB.");
        var normalizedType = contentType.ToLowerInvariant(); if (normalizedType is not ("image/jpeg" or "image/png" or "application/pdf")) throw new OperationalOperationException("Delivery proof must be JPEG, PNG, or PDF.");
        var confirmation = await Db.DeliveryConfirmations.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == confirmationId, ct) ?? throw new OperationalOperationException("Delivery confirmation not found.");
        var dispatch = await Db.DistributionDispatches.SingleAsync(x => x.TenantId == tenant && x.Id == confirmation.DistributionDispatchId, ct); await EnsureRouteScopeAsync(dispatch.DeliveryRouteId, dispatch.DispatchDate, ct);
        var id = Guid.NewGuid(); var hash = Convert.ToHexString(SHA256.HashData(content)); var key = await ArtifactStorage.StoreAsync(tenant, id, content, ct);
        try
        {
            var setting = await Db.TenantDistributionSettings.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant, ct);
            var proof = new DeliveryProof { TenantId = tenant, Id = id, DeliveryConfirmationId = confirmation.Id, StorageKey = key,
                ContentType = normalizedType, Sha256 = hash, LengthBytes = content.LongLength, UploadedAtUtc = DateTimeOffset.UtcNow,
                UploadedBy = actor, RetainUntilUtc = DateTimeOffset.UtcNow.AddDays(setting?.ProofRetentionDays ?? 365) };
            Db.DeliveryProofs.Add(proof); AddAudit(tenant, nameof(DeliveryProof), proof.Id, "DeliveryProofStored", actor, $"confirmation={confirmation.Id}; sha256={hash}; bytes={content.LongLength}.");
            await Db.SaveChangesAsync(ct); return proof;
        }
        catch { await ArtifactStorage.DeleteAsync(key, CancellationToken.None); throw; }
    }

    public async Task<(string ContentType, byte[] Content)?> ReadDeliveryProofAsync(Guid proofId, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionView, ct);
        var proof = await Db.DeliveryProofs.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == proofId, ct); if (proof is null) return null;
        var confirmation = await Db.DeliveryConfirmations.SingleAsync(x => x.TenantId == tenant && x.Id == proof.DeliveryConfirmationId, ct);
        var dispatch = await Db.DistributionDispatches.SingleAsync(x => x.TenantId == tenant && x.Id == confirmation.DistributionDispatchId, ct); await EnsureRouteScopeAsync(dispatch.DeliveryRouteId, dispatch.DispatchDate, ct);
        var bytes = await ArtifactStorage.ReadAsync(proof.StorageKey, ct); return bytes is null ? null : (proof.ContentType, bytes);
    }

    public async Task<byte[]> RenderInvoicePdfAsync(Guid invoiceId, CancellationToken ct)
    {
        var tenant = RequireTenantId(); await RequirePermissionAsync(TenantMilkCollectionPermission.DistributionView, ct);
        var invoice = await Db.CustomerInvoices.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == invoiceId, ct) ?? throw new OperationalOperationException("Invoice not found.");
        var lines = await Db.CustomerInvoiceItems.AsNoTracking().Where(x => x.TenantId == tenant && x.CustomerInvoiceId == invoice.Id).ToListAsync(ct);
        QuestPDF.Settings.License = LicenseType.Community;
        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4); page.Margin(36); page.DefaultTextStyle(s => s.FontSize(10));
            page.Header().Column(c => { c.Item().Text(invoice.CustomerNameSnapshot).FontSize(20).Bold(); c.Item().Text($"Invoice {invoice.InvoiceNumber}").FontSize(14); c.Item().Text($"Date {invoice.InvoiceDate:dd MMM yyyy} · Due {invoice.DueDate:dd MMM yyyy}"); c.Item().Text(invoice.BillingAddressSnapshot); if (!string.IsNullOrWhiteSpace(invoice.CustomerTaxRegistrationSnapshot)) c.Item().Text($"Tax registration: {invoice.CustomerTaxRegistrationSnapshot}"); });
            page.Content().PaddingVertical(16).Column(c =>
            {
                c.Item().Table(t => { t.ColumnsDefinition(cols => { cols.RelativeColumn(4); cols.RelativeColumn(); cols.RelativeColumn(); cols.RelativeColumn(2); });
                    t.Header(h => { h.Cell().Text("Product").Bold(); h.Cell().AlignRight().Text("Qty").Bold(); h.Cell().AlignRight().Text("Rate").Bold(); h.Cell().AlignRight().Text("Amount").Bold(); });
                    foreach (var line in lines) { t.Cell().Text(line.ProductNameSnapshot); t.Cell().AlignRight().Text(line.QuantityLitres.ToString("0.000", CultureInfo.InvariantCulture)); t.Cell().AlignRight().Text(line.UnitRate.ToString("0.0000", CultureInfo.InvariantCulture)); t.Cell().AlignRight().Text(line.LineTotal.ToString("0.00", CultureInfo.InvariantCulture)); }
                });
                c.Item().PaddingTop(14).AlignRight().Column(t => { t.Item().Text($"Subtotal: {invoice.Subtotal:0.00}"); t.Item().Text($"Discount: {invoice.DiscountAmount:0.00}"); t.Item().Text($"Tax: {invoice.TaxAmount:0.00}"); t.Item().Text($"Total: {invoice.TotalAmount:0.00}").Bold().FontSize(13); });
            });
            page.Footer().AlignCenter().Text($"Generated {DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm} UTC");
        })).GeneratePdf();
    }
}
