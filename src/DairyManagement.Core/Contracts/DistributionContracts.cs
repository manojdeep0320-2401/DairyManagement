using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record CustomerCreditNoteRequest(Guid InvoiceId, decimal Amount, string Reason, Guid IdempotencyKey);

public sealed record CustomerCreditOverrideRequest(Guid CustomerId, Guid OrderId, string Reason);

public sealed record CustomerInvoiceSummary(Guid Id, string InvoiceNumber, string CustomerName, DateOnly InvoiceDate, DateOnly DueDate, decimal TotalAmount, decimal PaidAmount, CustomerInvoiceStatus Status);

public sealed record CustomerOrderLineRequest(Guid ProductId, decimal QuantityLitres);

public sealed record CustomerOrderRequest(Guid CustomerId, Guid AddressId, DateOnly DeliveryDate, ShiftType ShiftType, Guid IdempotencyKey, string? Notes, IReadOnlyList<CustomerOrderLineRequest> Items);

public sealed record CustomerOrderSummary(Guid Id, string OrderNumber, string CustomerName, DateOnly DeliveryDate, ShiftType ShiftType, CustomerOrderStatus Status, decimal OrderedQuantityLitres);

public sealed record CustomerOutstandingSummary(Guid CustomerId, string CustomerCode, string CustomerName, decimal CreditLimit, decimal Outstanding, decimal CommittedExposure, decimal AvailableCredit, bool IsOverdue);

public sealed record CustomerPaymentAllocationRequest(Guid InvoiceId, decimal Amount);

public sealed record CustomerPaymentRequest(Guid CustomerId, CustomerPaymentMethod Method, decimal Amount, DateOnly BusinessDate, string? Reference, Guid IdempotencyKey, IReadOnlyList<CustomerPaymentAllocationRequest> Allocations);

public sealed record CustomerSellingRateRequest(Guid? CustomerId, Guid ProductId, decimal RatePerLitre, DateOnly EffectiveFrom, DateOnly? EffectiveTo, string? Reason);

public sealed record DeliveryConfirmationLineRequest(Guid DispatchItemId, decimal DeliveredQuantityLitres, decimal ReturnedQuantityLitres, string? Reason);

public sealed record DeliveryConfirmationRequest(Guid DispatchId, Guid CustomerId, Guid AddressId, DeliveryStatus Status, DateTimeOffset ConfirmedAtUtc, Guid IdempotencyKey, string? ReceiverName, string? ReceiverPhone, DeliveryFailureReason? FailureReason, string? Reason, decimal? Latitude, decimal? Longitude, decimal? GpsAccuracyMeters, DateTimeOffset? GpsCapturedAtUtc, IReadOnlyList<DeliveryConfirmationLineRequest> Items);

public sealed record DeliveryRouteRequest(string RouteCode, string RouteName, Guid? CentreId, ShiftType ShiftType);

public sealed record DeliveryRouteStopRequest(Guid DeliveryRouteId, Guid CustomerId, Guid AddressId, int Sequence, decimal PlannedQuantityLitres);

public sealed record DistributionCustomerAddressRequest(Guid CustomerId, string Label, string AddressLine, string? City, string? District, string? State, string? PostalCode, decimal? Latitude, decimal? Longitude, bool IsDefault);

public sealed record DistributionCustomerRequest(string CustomerCode, string CustomerName, DistributionCustomerType CustomerType, string? MobileNumber, string? Email, string? BillingAddress, string? TaxRegistrationNumber, decimal CreditLimit, int PaymentTermsDays, bool IsActive);

public sealed record DistributionCustomerSummary(Guid Id, string CustomerCode, string CustomerName, DistributionCustomerType CustomerType, string? MobileNumber, decimal CreditLimit, decimal Outstanding, bool IsActive, bool IsCreditSuspended);

public sealed record DistributionDispatchLineRequest(Guid OrderItemId, Guid TankId, Guid BatchId, decimal QuantityLitres);

public sealed record DistributionDispatchRequest(string DispatchNumber, Guid CentreId, Guid RouteId, Guid? RouteAssignmentId, DateOnly DispatchDate, ShiftType ShiftType, Guid IdempotencyKey, IReadOnlyList<DistributionDispatchLineRequest> Items);

public sealed record DistributionDispatchSummary(Guid Id, string DispatchNumber, string RouteName, DateOnly DispatchDate, ShiftType ShiftType, DistributionDispatchStatus Status, decimal QuantityLitres, string? DriverName, string? VehicleRegistration);

public sealed record DistributionReportSummary(DateOnly From, DateOnly To, decimal DispatchedLitres, decimal DeliveredLitres, decimal ReturnedLitres, decimal WastageLitres, decimal SalesAmount, decimal ReceiptsAmount, decimal OutstandingAmount, int OpenDeliveries);
public sealed record DistributionReportLine(string Label, decimal QuantityLitres, decimal Amount, int Records);
public sealed record DistributionReportDetails(DateOnly From, DateOnly To,
    IReadOnlyList<DistributionReportLine> DailyDispatches,
    IReadOnlyList<DistributionReportLine> RouteDeliveries,
    IReadOnlyList<DistributionReportLine> CustomerSales,
    IReadOnlyList<DistributionReportLine> ProductSales,
    IReadOnlyList<DistributionReportLine> Returns,
    IReadOnlyList<DistributionReportLine> Wastage,
    IReadOnlyList<DistributionReportLine> PaymentCollections,
    IReadOnlyList<DistributionReportLine> CentreDispatches,
    IReadOnlyList<DistributionReportLine> VehicleDispatches,
    IReadOnlyList<CustomerOutstandingSummary> OutstandingCustomers,
    IReadOnlyList<CustomerInvoiceSummary> OverdueInvoices,
    string GrossMarginNote);

public sealed record DistributionSettingsRequest(string TimeZoneId, int ReservationExpiryHours, int ProofRetentionDays);

public sealed record DistributionStockAvailability(Guid CentreId, Guid TankId, Guid BatchId, MilkType MilkType, bool IsMixed, decimal PhysicalQuantityLitres, decimal ReservedQuantityLitres, decimal AvailableQuantityLitres, MilkBatchQualityStatus QualityStatus);

public sealed record DistributionTaxComponentRequest(string ComponentCode, decimal RatePercent, int SortOrder);

public sealed record DistributionTaxRuleRequest(Guid ProductId, string TaxCode, bool IsTaxExempt, DateOnly EffectiveFrom, DateOnly? EffectiveTo, IReadOnlyList<DistributionTaxComponentRequest> Components);

public sealed record DistributionVehicleProfileRequest(Guid ExpenseVehicleId, decimal CapacityLitres, bool SupportsCowMilk, bool SupportsBuffaloMilk, bool SupportsMixedMilk);

public sealed record InvoiceDeliveryLineRequest(Guid DeliveryConfirmationItemId, decimal DiscountAmount);

public sealed record InvoiceRequest(Guid CustomerId, DateOnly InvoiceDate, Guid IdempotencyKey, IReadOnlyList<InvoiceDeliveryLineRequest> Items, string? Reason);

public sealed record MilkProductRequest(string ProductCode, string ProductName, MilkType? MilkType, string UnitOfMeasure, bool RequiresMixedBatch, bool IsActive);

public sealed record MilkReturnLineRequest(Guid DispatchItemId, decimal QuantityLitres);

public sealed record RecurringOrderRequest(string ScheduleCode, Guid CustomerId, Guid AddressId, RecurringOrderFrequency Frequency, int DaysOfWeekMask, ShiftType ShiftType, DateOnly StartDate, DateOnly? EndDate, IReadOnlyList<CustomerOrderLineRequest> Items);

public sealed record ReturnDispositionRequest(ReturnDisposition Disposition, string Reason, Guid DestinationTankId);

public sealed record ReturnInspectionRequest(Guid ReturnItemId, Guid? QualityStandardId, decimal? FatPercentage, decimal? SNFPercentage, decimal? TemperatureCelsius, decimal? Density, string? DensityUnit, decimal? Acidity, string? AcidityUnit, string? AcidityMethod, string TestMethod, string? Notes, IReadOnlyList<ReturnQualityAssayRequest> Assays);

public sealed record ReturnQualityAssayRequest(MilkAdulterationTestType TestType, MilkAdulterationResult Result, string? Method);

public sealed record ReturnRequest(Guid DispatchId, Guid DeliveryConfirmationId, Guid QuarantineTankId, string Reason, decimal? TemperatureCelsius, Guid IdempotencyKey, IReadOnlyList<MilkReturnLineRequest> Items);

public sealed record RouteAssignmentRequest(Guid RouteId, DateOnly BusinessDate, Guid DriverWorkerId, Guid VehicleProfileId);

public sealed record WastageRequest(Guid? ReturnItemId, Guid? DispatchItemId, Guid BatchId, Guid TankId, decimal QuantityLitres, string Reason, Guid IdempotencyKey);

public interface IDistributionService
{
    Task<IReadOnlyList<DistributionCustomerSummary>> SearchCustomersAsync(string? search, int page, int pageSize, CancellationToken ct);
    Task<DistributionCustomerSummary> CreateCustomerAsync(DistributionCustomerRequest request, CancellationToken ct);
    Task<IReadOnlyList<DistributionCustomerAddress>> GetAddressesAsync(Guid customerId, CancellationToken ct);
    Task<DistributionCustomerAddress> AddAddressAsync(DistributionCustomerAddressRequest request, CancellationToken ct);
    Task<IReadOnlyList<MilkProduct>> SearchProductsAsync(string? search, CancellationToken ct);
    Task<MilkProduct> CreateProductAsync(MilkProductRequest request, CancellationToken ct);
    Task<CustomerSellingRate> CreateRateDraftAsync(CustomerSellingRateRequest request, CancellationToken ct);
    Task<CustomerSellingRate> ApproveRateAsync(Guid id, string reason, CancellationToken ct);
    Task<DistributionTaxRule> CreateTaxRuleDraftAsync(DistributionTaxRuleRequest request, CancellationToken ct);
    Task<DistributionTaxRule> ApproveTaxRuleAsync(Guid id, string reason, CancellationToken ct);
    Task<CustomerOrderSummary> CreateOrderAsync(CustomerOrderRequest request, CancellationToken ct);
    Task<CustomerOrderSummary> ConfirmOrderAsync(Guid id, string? expectedVersion, CancellationToken ct);
    Task<CustomerOrderSummary> CancelOrderAsync(Guid id, string reason, CancellationToken ct);
    Task<Guid> CreateRecurringOrderAsync(RecurringOrderRequest request, CancellationToken ct);
    Task<int> GenerateRecurringOrdersAsync(DateOnly businessDate, CancellationToken ct);
    Task<IReadOnlyList<CustomerOrderSummary>> SearchOrdersAsync(DateOnly? date, CustomerOrderStatus? status, int page, CancellationToken ct);
    Task<DeliveryRoute> CreateRouteAsync(DeliveryRouteRequest request, CancellationToken ct);
    Task<DeliveryRouteStop> AddRouteStopAsync(DeliveryRouteStopRequest request, CancellationToken ct);
    Task<DistributionVehicleProfile> SaveVehicleProfileAsync(DistributionVehicleProfileRequest request, CancellationToken ct);
    Task<DeliveryRouteAssignment> AssignRouteAsync(RouteAssignmentRequest request, CancellationToken ct);
    Task<IReadOnlyList<DistributionStockAvailability>> GetAvailabilityAsync(Guid centreId, Guid? tankId, CancellationToken ct);
    Task<DistributionDispatchSummary> CreateDispatchAsync(DistributionDispatchRequest request, CancellationToken ct);
    Task<DistributionDispatchSummary> SubmitDispatchAsync(Guid id, string expectedVersion, CancellationToken ct);
    Task<DistributionDispatchSummary> ApproveDispatchAsync(Guid id, string expectedVersion, string reason, CancellationToken ct);
    Task<DistributionDispatchSummary> PostDispatchAsync(Guid id, string expectedVersion, CancellationToken ct);
    Task<DeliveryConfirmation> ConfirmDeliveryAsync(DeliveryConfirmationRequest request, CancellationToken ct);
    Task<MilkReturn> ReceiveReturnAsync(ReturnRequest request, CancellationToken ct);
    Task<ReturnQualityInspection> RecordReturnInspectionAsync(ReturnInspectionRequest request, CancellationToken ct);
    Task ApproveReturnDispositionAsync(Guid returnItemId, ReturnDispositionRequest request, CancellationToken ct);
    Task<DistributionWastage> RequestWastageAsync(WastageRequest request, CancellationToken ct);
    Task<DistributionWastage> ReviewWastageAsync(Guid id, bool approve, string reason, string expectedVersion, CancellationToken ct);
    Task<CustomerInvoice> CreateInvoiceAsync(InvoiceRequest request, CancellationToken ct);
    Task<CustomerCreditNote> CreateCreditNoteAsync(CustomerCreditNoteRequest request, CancellationToken ct);
    Task<CustomerPayment> RecordPaymentAsync(CustomerPaymentRequest request, CancellationToken ct);
    Task<CustomerPayment> ConfirmBankPaymentAsync(Guid paymentId, string reference, IReadOnlyList<CustomerPaymentAllocationRequest> allocations, CancellationToken ct);
    Task<CustomerPaymentReversal> ReversePaymentAsync(Guid paymentId, decimal amount, string reason, Guid idempotencyKey, CancellationToken ct);
    Task<DeliveryProof> AddDeliveryProofAsync(Guid confirmationId, string contentType, byte[] content, CancellationToken ct);
    Task<(string ContentType, byte[] Content)?> ReadDeliveryProofAsync(Guid proofId, CancellationToken ct);
    Task<byte[]> RenderInvoicePdfAsync(Guid invoiceId, CancellationToken ct);
    Task<CustomerCreditOverride> OverrideCreditAsync(CustomerCreditOverrideRequest request, CancellationToken ct);
    Task<IReadOnlyList<CustomerInvoiceSummary>> SearchInvoicesAsync(Guid? customerId, bool overdueOnly, int page, CancellationToken ct);
    Task<IReadOnlyList<CustomerOutstandingSummary>> GetOutstandingAsync(CancellationToken ct);
    Task<DistributionReportSummary> GetReportSummaryAsync(DateOnly from, DateOnly to, Guid? centreId, CancellationToken ct);
    Task<DistributionReportDetails> GetReportDetailsAsync(DateOnly from, DateOnly to, Guid? centreId, CancellationToken ct);
    Task<TenantDistributionSettings> SaveSettingsAsync(DistributionSettingsRequest request, CancellationToken ct);
}
