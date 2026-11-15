using Microsoft.AspNetCore.Mvc.Rendering;
using DairyManagement.Core.Contracts;

namespace DairyManagement.Web.ViewModels;

public sealed class DistributionPageViewModel
{
    public required string PageKey { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public IReadOnlyList<string> Headers { get; init; } = [];
    public IReadOnlyList<DistributionGridRow> Rows { get; init; } = [];
    public IReadOnlyList<DistributionMetric> Metrics { get; init; } = [];
    public IReadOnlyList<SelectListItem> Customers { get; init; } = [];
    public IReadOnlyList<SelectListItem> Addresses { get; init; } = [];
    public IReadOnlyList<SelectListItem> Products { get; init; } = [];
    public IReadOnlyList<SelectListItem> Routes { get; init; } = [];
    public IReadOnlyList<SelectListItem> Assignments { get; init; } = [];
    public IReadOnlyList<SelectListItem> Centres { get; init; } = [];
    public IReadOnlyList<SelectListItem> Workers { get; init; } = [];
    public IReadOnlyList<SelectListItem> Vehicles { get; init; } = [];
    public IReadOnlyList<SelectListItem> Tanks { get; init; } = [];
    public IReadOnlyList<SelectListItem> Batches { get; init; } = [];
    public IReadOnlyList<SelectListItem> Orders { get; init; } = [];
    public IReadOnlyList<SelectListItem> OrderItems { get; init; } = [];
    public IReadOnlyList<SelectListItem> Dispatches { get; init; } = [];
    public IReadOnlyList<SelectListItem> DeliveryConfirmations { get; init; } = [];
    public IReadOnlyList<SelectListItem> ReturnItems { get; init; } = [];
    public IReadOnlyList<SelectListItem> Invoices { get; init; } = [];
    public IReadOnlyList<SelectListItem> DispatchItems { get; init; } = [];
    public IReadOnlyList<SelectListItem> QualityStandards { get; init; } = [];
    public IReadOnlyList<DistributionProofItem> Proofs { get; init; } = [];
    public string? StatusMessage { get; init; }
    public string? Search { get; init; }
    public Guid? SelectedCustomerId { get; init; }
    public Guid? SelectedDispatchId { get; init; }
    public Guid? SelectedCentreId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public DistributionReportDetails? ReportDetails { get; init; }
    public IReadOnlyList<DistributionReportTable> ReportTables { get; init; } = [];
}

public sealed record DistributionGridRow(IReadOnlyList<string> Values, Guid? Id = null, string? Version = null);
public sealed record DistributionMetric(string Label, string Value, string? Hint = null);
public sealed record DistributionProofItem(Guid Id, string ConfirmationLabel, DateTimeOffset UploadedAtUtc, string ContentType);
public sealed record DistributionReportTable(string Title, IReadOnlyList<DistributionReportLine> Rows);

public sealed class DistributionCustomerForm
{
    public string CustomerCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string CustomerType { get; set; } = "Household";
    public string? MobileNumber { get; set; }
    public string? Email { get; set; }
    public string? BillingAddress { get; set; }
    public string? TaxRegistrationNumber { get; set; }
    public decimal CreditLimit { get; set; }
    public int PaymentTermsDays { get; set; }
}

public sealed class DistributionProductForm
{
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string? MilkType { get; set; }
    public string UnitOfMeasure { get; set; } = "Litre";
    public bool RequiresMixedBatch { get; set; }
}

public sealed class DistributionRateForm
{
    public Guid? CustomerId { get; set; }
    public Guid ProductId { get; set; }
    public decimal RatePerLitre { get; set; }
    public DateOnly EffectiveFrom { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly? EffectiveTo { get; set; }
    public string? Reason { get; set; }
}

public sealed class DistributionOrderForm
{
    public Guid CustomerId { get; set; }
    public Guid AddressId { get; set; }
    public Guid ProductId { get; set; }
    public decimal QuantityLitres { get; set; }
    public DateOnly DeliveryDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public string ShiftType { get; set; } = "Morning";
    public string? Notes { get; set; }
}

public sealed class DistributionAddressForm
{
    public Guid CustomerId { get; set; }
    public string Label { get; set; } = "Home";
    public string AddressLine { get; set; } = "";
    public string? City { get; set; }
    public string? District { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public bool IsDefault { get; set; }
}

public sealed class DistributionRouteForm
{
    public string RouteCode { get; set; } = "";
    public string RouteName { get; set; } = "";
    public Guid? CentreId { get; set; }
    public string ShiftType { get; set; } = "Morning";
}

public sealed class DistributionRouteStopForm
{
    public Guid RouteId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid AddressId { get; set; }
    public int Sequence { get; set; } = 1;
    public decimal PlannedQuantityLitres { get; set; }
}

public sealed class DistributionAssignmentForm
{
    public Guid RouteId { get; set; }
    public DateOnly BusinessDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public Guid DriverWorkerId { get; set; }
    public Guid VehicleProfileId { get; set; }
}

public sealed class DistributionVehicleForm
{
    public Guid ExpenseVehicleId { get; set; }
    public decimal CapacityLitres { get; set; }
    public bool SupportsCowMilk { get; set; } = true;
    public bool SupportsBuffaloMilk { get; set; } = true;
    public bool SupportsMixedMilk { get; set; }
}

public sealed class DistributionDispatchForm
{
    public string DispatchNumber { get; set; } = "";
    public Guid CentreId { get; set; }
    public Guid RouteId { get; set; }
    public Guid RouteAssignmentId { get; set; }
    public DateOnly DispatchDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public string ShiftType { get; set; } = "Morning";
    public Guid OrderItemId { get; set; }
    public Guid TankId { get; set; }
    public Guid BatchId { get; set; }
    public decimal QuantityLitres { get; set; }
}

public sealed class DistributionDecisionForm
{
    public Guid Id { get; set; }
    public string Reason { get; set; } = "";
    public string? ExpectedVersion { get; set; }
    public bool Approve { get; set; }
}

public sealed class DistributionDeliveryForm
{
    public Guid DispatchId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid AddressId { get; set; }
    public Guid DispatchItemId { get; set; }
    public decimal DeliveredQuantityLitres { get; set; }
    public decimal ReturnedQuantityLitres { get; set; }
    public string Status { get; set; } = "Delivered";
    public string? ReceiverName { get; set; }
    public string? ReceiverPhone { get; set; }
    public string? FailureReason { get; set; }
    public string? Reason { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public decimal? GpsAccuracyMeters { get; set; }
    public DateTimeOffset? GpsCapturedAtUtc { get; set; }
}

public sealed class DistributionReturnForm
{
    public Guid DispatchId { get; set; }
    public Guid DeliveryConfirmationId { get; set; }
    public Guid QuarantineTankId { get; set; }
    public Guid DispatchItemId { get; set; }
    public decimal QuantityLitres { get; set; }
    public string Reason { get; set; } = "";
    public decimal? TemperatureCelsius { get; set; }
}

public sealed class DistributionInvoiceForm
{
    public Guid CustomerId { get; set; }
    public Guid DeliveryConfirmationItemId { get; set; }
    public decimal DiscountAmount { get; set; }
    public DateOnly InvoiceDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public string? Reason { get; set; }
}

public sealed class DistributionPaymentForm
{
    public Guid CustomerId { get; set; }
    public Guid[] InvoiceIds { get; set; } = [];
    public decimal Amount { get; set; }
    public decimal[] AllocationAmounts { get; set; } = [];
    public string Method { get; set; } = "Cash";
    public DateOnly BusinessDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public string? Reference { get; set; }
}

public sealed class DistributionSettingsForm
{
    public string TimeZoneId { get; set; } = "Asia/Kolkata";
    public int ReservationExpiryHours { get; set; } = 24;
    public int ProofRetentionDays { get; set; } = 365;
}
