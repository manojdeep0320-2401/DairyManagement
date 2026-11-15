using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Web.ViewModels;

public sealed class ChillingOperationsPageViewModel
{
    public string Section { get; set; } = "Dashboard";
    public DateOnly From { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(-6));
    public DateOnly To { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public IReadOnlyList<ChillingCentreListItem> Centres { get; set; } = [];
    public IReadOnlyList<MilkStorageTankDetails> Tanks { get; set; } = [];
    public IReadOnlyList<ChillingCentreDashboard> Dashboard { get; set; } = [];
    public IReadOnlyList<ChillingAlertDetails> Alerts { get; set; } = [];
    public IReadOnlyList<MilkTankStockDetails> Stock { get; set; } = [];
    public IReadOnlyList<MilkReceiptDetails> Receipts { get; set; } = [];
    public IReadOnlyList<MilkBatchDetails> Batches { get; set; } = [];
    public IReadOnlyList<TankTemperatureReadingDetails> Temperatures { get; set; } = [];
    public IReadOnlyList<MilkTransferDetails> Transfers { get; set; } = [];
    public IReadOnlyList<MilkDispatchDetails> Dispatches { get; set; } = [];
    public IReadOnlyList<MilkStockAdjustmentDetails> Adjustments { get; set; } = [];
    public IReadOnlyList<TankMaintenanceDetails> Maintenance { get; set; } = [];
    public IReadOnlyList<ChillingReportRow> Report { get; set; } = [];
    public IReadOnlyList<StockReconciliationResult> Reconciliation { get; set; } = [];
    public Guid? SelectedCentreId { get; set; }
    public ChillingSettingsDetails? Settings { get; set; }
    public ReceiptEntryForm ReceiptForm { get; set; } = new();
    public TemperatureEntryForm TemperatureForm { get; set; } = new();
    public TransferEntryForm TransferForm { get; set; } = new();
    public DispatchEntryForm DispatchForm { get; set; } = new();
    public AdjustmentEntryForm AdjustmentForm { get; set; } = new();
    public MaintenanceEntryForm MaintenanceForm { get; set; } = new();
    public TemperatureSettingsForm SettingsForm { get; set; } = new();
    public BatchMixingForm BatchMixForm { get; set; } = new();
}

public sealed class ReceiptEntryForm
{
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
    [Required] public Guid CentreId { get; set; }
    [Required] public Guid TankId { get; set; }
    [Required, StringLength(32)] public string ReceiptNumber { get; set; } = "";
    public DateTimeOffset ReceivedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    [Required] public Guid CollectionId { get; set; }
    public MilkType MilkType { get; set; } = MilkType.Cow;
    [Range(typeof(decimal), "0.001", "999999999.999")] public decimal ReceivedQuantityLitres { get; set; }
    [Range(typeof(decimal), "0", "999999999.999")] public decimal AcceptedQuantityLitres { get; set; }
    [Range(typeof(decimal), "0", "999999999.999")] public decimal HeldQuantityLitres { get; set; }
    [Range(typeof(decimal), "0", "999999999.999")] public decimal RejectedQuantityLitres { get; set; }
    [StringLength(500)] public string? DiscrepancyReason { get; set; }
    [StringLength(1000)] public string? Remarks { get; set; }
}

public sealed class TemperatureEntryForm
{
    [Required] public Guid TankId { get; set; }
    public Guid? IdempotencyKey { get; set; } = Guid.NewGuid();
    [Range(typeof(decimal), "-100", "100")] public decimal TemperatureCelsius { get; set; }
    public DateTimeOffset MeasuredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    [StringLength(100)] public string? DeviceId { get; set; }
    [StringLength(1000)] public string? Remarks { get; set; }
}

public sealed class TransferEntryForm
{
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
    public Guid SourceCentreId { get; set; }
    public Guid SourceTankId { get; set; }
    public Guid DestinationCentreId { get; set; }
    public Guid DestinationTankId { get; set; }
    [Range(typeof(decimal), "0.001", "999999999.999")] public decimal QuantityLitres { get; set; }
    [StringLength(1000)] public string? Remarks { get; set; }
}

public sealed class DispatchEntryForm
{
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
    public Guid CentreId { get; set; }
    public Guid TankId { get; set; }
    [Required, StringLength(48)] public string DestinationType { get; set; } = "DairyPlant";
    [StringLength(160)] public string? DestinationReference { get; set; }
    [StringLength(32)] public string? VehicleNumber { get; set; }
    [StringLength(120)] public string? DriverName { get; set; }
    [Range(typeof(decimal), "0.001", "999999999.999")] public decimal QuantityLitres { get; set; }
    [StringLength(1000)] public string? Remarks { get; set; }
}

public sealed class AdjustmentEntryForm
{
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
    public Guid CentreId { get; set; }
    public Guid TankId { get; set; }
    public MilkStockAdjustmentType Type { get; set; } = MilkStockAdjustmentType.Wastage;
    public MilkLossType? LossType { get; set; }
    public Guid? BatchId { get; set; }
    public MilkType MilkType { get; set; } = MilkType.Cow;
    [Range(typeof(decimal), "0", "999999999.999")] public decimal QuantityLitres { get; set; }
    [Range(typeof(decimal), "0", "999999999.999")] public decimal? CountedQuantityLitres { get; set; }
    [Required, StringLength(500, MinimumLength = 3)] public string Reason { get; set; } = "";
}

public sealed class MaintenanceEntryForm
{
    public Guid TankId { get; set; }
    [Required, StringLength(500, MinimumLength = 3)] public string Reason { get; set; } = "";
    public TankCleaningType CleaningType { get; set; } = TankCleaningType.Routine;
    public DateTimeOffset StartedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateOnly? NextScheduledCleaningDate { get; set; }
    [StringLength(1000)] public string? Remarks { get; set; }
}

public sealed class TemperatureSettingsForm
{
    [Range(typeof(decimal), "-100", "100")] public decimal? WarningMinimumCelsius { get; set; }
    [Range(typeof(decimal), "-100", "100")] public decimal? WarningMaximumCelsius { get; set; }
    [Range(typeof(decimal), "-100", "100")] public decimal? CriticalMinimumCelsius { get; set; }
    [Range(typeof(decimal), "-100", "100")] public decimal? CriticalMaximumCelsius { get; set; }
    [Range(1, 10080)] public int? StaleReadingAfterMinutes { get; set; }
    [Range(1, 10080)] public int? MissingReadingAfterMinutes { get; set; }
}

public sealed class BatchMixingForm
{
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
    public Guid CentreId { get; set; }
    public Guid TankId { get; set; }
    public Guid FirstBatchId { get; set; }
    [Range(typeof(decimal), "0.001", "999999999.999")] public decimal FirstQuantityLitres { get; set; }
    public Guid SecondBatchId { get; set; }
    [Range(typeof(decimal), "0.001", "999999999.999")] public decimal SecondQuantityLitres { get; set; }
    [Required, StringLength(500, MinimumLength = 3)] public string Reason { get; set; } = "";
}
