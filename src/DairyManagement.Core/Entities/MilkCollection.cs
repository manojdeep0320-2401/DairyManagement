namespace DairyManagement.Core.Entities;

public enum MilkType
{
    Cow = 1,
    Buffalo = 2
}

public enum MilkPricingStatus
{
    PendingPricing = 1,
    Priced = 2,
    RequiresReview = 3
}

public enum MilkCollectionStatus
{
    Recorded = 1,
    RequiresReview = 2,
    Corrected = 3,
    Settled = 4
}

public enum MilkCollectionSyncStatus
{
    ServerRecorded = 1,
    PendingSync = 2,
    Conflict = 3
}

public enum TenantGpsPolicy { Optional = 1, RequireWhenAvailable = 2, Strict = 3 }
public enum GpsCaptureStatus { NotProvided = 1, Captured = 2, PermissionDenied = 3, Unavailable = 4, Inaccurate = 5, RetentionExpired = 6 }
public enum TenantMilkCollectionPermission
{
    CorrectCollections = 1,
    ViewGps = 2,
    [System.ComponentModel.DataAnnotations.Display(Name = "RateChart.Approve")]
    RateChartApprove = 3,
    [System.ComponentModel.DataAnnotations.Display(Name = "View farmer ledger")]
    ViewFarmerLedger = 4,
    [System.ComponentModel.DataAnnotations.Display(Name = "Record farmer payments")]
    RecordFarmerPayments = 5,
    [System.ComponentModel.DataAnnotations.Display(Name = "Reports.View")]
    ReportsView = 6,
    [System.ComponentModel.DataAnnotations.Display(Name = "Reports.Export")]
    ReportsExport = 7,
    [System.ComponentModel.DataAnnotations.Display(Name = "Advances.View")]
    AdvancesView = 8,
    [System.ComponentModel.DataAnnotations.Display(Name = "Advances.Create")]
    AdvancesCreate = 9,
    [System.ComponentModel.DataAnnotations.Display(Name = "Advances.Approve")]
    AdvancesApprove = 10,
    [System.ComponentModel.DataAnnotations.Display(Name = "Advances.Disburse")]
    AdvancesDisburse = 11,
    [System.ComponentModel.DataAnnotations.Display(Name = "Advances.ConfigureRecovery")]
    AdvancesConfigureRecovery = 12,
    [System.ComponentModel.DataAnnotations.Display(Name = "Advances.RecordRepayment")]
    AdvancesRecordRepayment = 13,
    [System.ComponentModel.DataAnnotations.Display(Name = "Advances.Reverse")]
    AdvancesReverse = 14,
    [System.ComponentModel.DataAnnotations.Display(Name = "Inventory.Manage")]
    InventoryManage = 15,
    [System.ComponentModel.DataAnnotations.Display(Name = "Quality.View")]
    QualityView = 16,
    [System.ComponentModel.DataAnnotations.Display(Name = "Quality.Configure")]
    QualityConfigure = 17,
    [System.ComponentModel.DataAnnotations.Display(Name = "Quality.StandardsManage")]
    QualityStandardsManage = 18,
    [System.ComponentModel.DataAnnotations.Display(Name = "Quality.StandardsApprove")]
    QualityStandardsApprove = 19,
    [System.ComponentModel.DataAnnotations.Display(Name = "Quality.RecordTests")]
    QualityRecordTests = 20,
    [System.ComponentModel.DataAnnotations.Display(Name = "Quality.Decide")]
    QualityDecide = 21,
    [System.ComponentModel.DataAnnotations.Display(Name = "Quality.RetestApprove")]
    QualityRetestApprove = 22,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.View")]
    ChillingView = 23,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.CentresManage")]
    ChillingCentresManage = 24,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.TanksManage")]
    ChillingTanksManage = 25,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.StaffManage")]
    ChillingStaffManage = 26,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.ReceiptsManage")]
    ChillingReceiptsManage = 27,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.TemperatureRecord")]
    ChillingTemperatureRecord = 28,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.MaintenanceManage")]
    ChillingMaintenanceManage = 29,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.TransferCreate")]
    ChillingTransferCreate = 30,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.TransferApprove")]
    ChillingTransferApprove = 31,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.TransferDispatch")]
    ChillingTransferDispatch = 32,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.TransferReceive")]
    ChillingTransferReceive = 33,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.Dispatch")]
    ChillingDispatch = 34,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.LossRequest")]
    ChillingLossRequest = 35,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.LossApprove")]
    ChillingLossApprove = 36,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.Reconcile")]
    ChillingReconcile = 37,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.SettingsManage")]
    ChillingSettingsManage = 38,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.TemperatureCorrect")]
    ChillingTemperatureCorrect = 39,
    [System.ComponentModel.DataAnnotations.Display(Name = "Chilling.BatchesMix")]
    ChillingBatchesMix = 40,
    WorkforceView = 41,
    WorkerManage = 42,
    WorksiteAssign = 43,
    ShiftManage = 44,
    AttendanceManage = 45,
    AttendanceCorrectionApprove = 46,
    LeaveManage = 47,
    LeaveApprove = 48,
    OvertimeApprove = 49,
    IncentiveRuleManage = 50,
    IncentiveApprove = 51,
    CompensationManage = 52,
    PayrollGenerate = 53,
    PayrollApprove = 54,
    PayrollView = 55,
    PayrollExport = 56,
    PayrollPaymentRecord = 57,
    PayrollPaymentReverse = 58,
    AttendanceLocationView = 59,
    WorkforceSettingsManage = 60,
    [System.ComponentModel.DataAnnotations.Display(Name = "Expenses.View")]
    ExpensesView = 61,
    [System.ComponentModel.DataAnnotations.Display(Name = "Expenses.Create")]
    ExpensesCreate = 62,
    [System.ComponentModel.DataAnnotations.Display(Name = "Expenses.EditDraft")]
    ExpensesEditDraft = 63,
    [System.ComponentModel.DataAnnotations.Display(Name = "Expenses.Submit")]
    ExpensesSubmit = 64,
    [System.ComponentModel.DataAnnotations.Display(Name = "Expenses.Approve")]
    ExpensesApprove = 65,
    [System.ComponentModel.DataAnnotations.Display(Name = "Expenses.ApproveOverBudget")]
    ExpensesApproveOverBudget = 66,
    [System.ComponentModel.DataAnnotations.Display(Name = "Expenses.RecordPayment")]
    ExpensesRecordPayment = 67,
    [System.ComponentModel.DataAnnotations.Display(Name = "Expenses.Reverse")]
    ExpensesReverse = 68,
    [System.ComponentModel.DataAnnotations.Display(Name = "Expenses.ManageBudget")]
    ExpensesManageBudget = 69,
    [System.ComponentModel.DataAnnotations.Display(Name = "Expenses.Export")]
    ExpensesExport = 70,
    [System.ComponentModel.DataAnnotations.Display(Name = "BankPayments.View")]
    BankPaymentsView = 71,
    [System.ComponentModel.DataAnnotations.Display(Name = "BankPayments.CreateBatch")]
    BankPaymentsCreateBatch = 72,
    [System.ComponentModel.DataAnnotations.Display(Name = "BankPayments.Validate")]
    BankPaymentsValidate = 73,
    [System.ComponentModel.DataAnnotations.Display(Name = "BankPayments.Approve")]
    BankPaymentsApprove = 74,
    [System.ComponentModel.DataAnnotations.Display(Name = "BankPayments.Export")]
    BankPaymentsExport = 75,
    [System.ComponentModel.DataAnnotations.Display(Name = "BankPayments.MarkSubmitted")]
    BankPaymentsMarkSubmitted = 76,
    [System.ComponentModel.DataAnnotations.Display(Name = "BankPayments.ImportResponse")]
    BankPaymentsImportResponse = 77,
    [System.ComponentModel.DataAnnotations.Display(Name = "BankPayments.Reconcile")]
    BankPaymentsReconcile = 78,
    [System.ComponentModel.DataAnnotations.Display(Name = "BankPayments.Cancel")]
    BankPaymentsCancel = 79,
    [System.ComponentModel.DataAnnotations.Display(Name = "BankPayments.RetryFailed")]
    BankPaymentsRetryFailed = 80,
    [System.ComponentModel.DataAnnotations.Display(Name = "BankPayments.ViewSensitiveBankDetails")]
    BankPaymentsViewSensitiveBankDetails = 81,
    [System.ComponentModel.DataAnnotations.Display(Name = "BankPayments.ManageBeneficiaries")]
    BankPaymentsManageBeneficiaries = 82,
    [System.ComponentModel.DataAnnotations.Display(Name = "BankPayments.ManageTemplates")]
    BankPaymentsManageTemplates = 83,
    [System.ComponentModel.DataAnnotations.Display(Name = "BankPayments.Reports")]
    BankPaymentsReports = 84,
    [System.ComponentModel.DataAnnotations.Display(Name = "Distribution.View")]
    DistributionView = 85,
    [System.ComponentModel.DataAnnotations.Display(Name = "Distribution.ManageCustomers")]
    DistributionManageCustomers = 86,
    [System.ComponentModel.DataAnnotations.Display(Name = "Distribution.ManageRates")]
    DistributionManageRates = 87,
    [System.ComponentModel.DataAnnotations.Display(Name = "Distribution.ManageOrders")]
    DistributionManageOrders = 88,
    [System.ComponentModel.DataAnnotations.Display(Name = "Distribution.PlanDispatch")]
    DistributionPlanDispatch = 89,
    [System.ComponentModel.DataAnnotations.Display(Name = "Distribution.ApproveDispatch")]
    DistributionApproveDispatch = 90,
    [System.ComponentModel.DataAnnotations.Display(Name = "Distribution.ConfirmDelivery")]
    DistributionConfirmDelivery = 91,
    [System.ComponentModel.DataAnnotations.Display(Name = "Distribution.ManageReturns")]
    DistributionManageReturns = 92,
    [System.ComponentModel.DataAnnotations.Display(Name = "Distribution.ApproveWastage")]
    DistributionApproveWastage = 93,
    [System.ComponentModel.DataAnnotations.Display(Name = "Distribution.CreateInvoices")]
    DistributionCreateInvoices = 94,
    [System.ComponentModel.DataAnnotations.Display(Name = "Distribution.RecordPayments")]
    DistributionRecordPayments = 95,
    [System.ComponentModel.DataAnnotations.Display(Name = "Distribution.OverrideCredit")]
    DistributionOverrideCredit = 96,
    [System.ComponentModel.DataAnnotations.Display(Name = "Distribution.ExportReports")]
    DistributionExportReports = 97,
    [System.ComponentModel.DataAnnotations.Display(Name = "Livestock.View")]
    LivestockView = 98,
    [System.ComponentModel.DataAnnotations.Display(Name = "Livestock.ManageAnimals")]
    LivestockManageAnimals = 99,
    [System.ComponentModel.DataAnnotations.Display(Name = "Livestock.RecordHealthObservation")]
    LivestockRecordHealthObservation = 100,
    [System.ComponentModel.DataAnnotations.Display(Name = "Livestock.ManageHealthRecords")]
    LivestockManageHealthRecords = 101,
    [System.ComponentModel.DataAnnotations.Display(Name = "Livestock.ConfirmClinicalRecord")]
    LivestockConfirmClinicalRecord = 102,
    [System.ComponentModel.DataAnnotations.Display(Name = "Livestock.RecordVaccination")]
    LivestockRecordVaccination = 103,
    [System.ComponentModel.DataAnnotations.Display(Name = "Livestock.RecordTreatment")]
    LivestockRecordTreatment = 104,
    [System.ComponentModel.DataAnnotations.Display(Name = "Livestock.ManageBreeding")]
    LivestockManageBreeding = 105,
    [System.ComponentModel.DataAnnotations.Display(Name = "Livestock.ManageProduction")]
    LivestockManageProduction = 106,
    [System.ComponentModel.DataAnnotations.Display(Name = "Livestock.ManageWithdrawal")]
    LivestockManageWithdrawal = 107,
    [System.ComponentModel.DataAnnotations.Display(Name = "Livestock.ClearWithdrawal")]
    LivestockClearWithdrawal = 108,
    [System.ComponentModel.DataAnnotations.Display(Name = "Livestock.ExportReports")]
    LivestockExportReports = 109,
    [System.ComponentModel.DataAnnotations.Display(Name = "Livestock.ManageSchedules")]
    LivestockManageSchedules = 110,
    [System.ComponentModel.DataAnnotations.Display(Name = "Livestock.ReviewCorrectionRequests")]
    LivestockReviewCorrectionRequests = 111
}

public sealed class MilkCollection : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FarmerId { get; set; }
    public Guid? CollectorId { get; set; }
    public Guid? RouteId { get; set; }
    public DateOnly CollectionDate { get; set; }
    public DateTimeOffset CollectionTimeUtc { get; set; }
    public ShiftType ShiftType { get; set; }
    public MilkType MilkType { get; set; }
    public decimal QuantityLitres { get; set; }
    public decimal FatPercentage { get; set; }
    public decimal SNFPercentage { get; set; }
    public decimal? RatePerLitre { get; set; }
    public decimal? TotalAmount { get; set; }
    public Guid? MilkRateChartId { get; set; }
    public Guid? MilkRateChartDetailId { get; set; }
    public MilkPricingStatus PricingStatus { get; set; } = MilkPricingStatus.PendingPricing;
    public MilkCollectionStatus CollectionStatus { get; set; } = MilkCollectionStatus.Recorded;
    public MilkCollectionSyncStatus SyncStatus { get; set; } = MilkCollectionSyncStatus.ServerRecorded;
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public decimal? LocationAccuracyMeters { get; set; }
    public DateTimeOffset? LocationCapturedAtUtc { get; set; }
    public GpsCaptureStatus LocationCaptureStatus { get; set; } = GpsCaptureStatus.NotProvided;
    public int GpsPolicyRevision { get; set; }
    public DateTimeOffset? LocationScrubbedAtUtc { get; set; }
    public int? LocationRetentionDays { get; set; }
    public Guid ClientEntryId { get; set; }
    public string? DeviceId { get; set; }
    public DateTimeOffset? ClientCreatedAtUtc { get; set; }
    public DateTimeOffset ServerReceivedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public required string CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }
    public string? ReviewReasons { get; set; }
    public bool IsWithdrawalHold { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Tenant-specific collection validation. No default Fat/SNF limits are seeded.</summary>
public sealed class TenantMilkCollectionSettings : ITenantOwnedEntity
{
    public Guid TenantId { get; set; }
    public required string TimeZoneId { get; set; }
    public int AllowedPastEntryDays { get; set; }
    public int AllowedFutureEntryDays { get; set; }
    public decimal MinimumFatPercentage { get; set; }
    public decimal MaximumFatPercentage { get; set; }
    public decimal ReviewMinimumFatPercentage { get; set; }
    public decimal ReviewMaximumFatPercentage { get; set; }
    public decimal MinimumSNFPercentage { get; set; }
    public decimal MaximumSNFPercentage { get; set; }
    public decimal ReviewMinimumSNFPercentage { get; set; }
    public decimal ReviewMaximumSNFPercentage { get; set; }
    public decimal? ReviewAboveQuantityLitres { get; set; }
    public TenantGpsPolicy GpsPolicy { get; set; } = TenantGpsPolicy.Optional;
    public int GpsPolicyRevision { get; set; } = 1;
    public decimal? MaximumGpsAccuracyMeters { get; set; }
    public int? GpsRetentionDays { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public required string UpdatedBy { get; set; }
}

/// <summary>Active grants are tenant scoped; grant/revoke changes are also written to operational audit.</summary>
public sealed class TenantUserPermissionGrant : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string UserId { get; set; }
    public TenantMilkCollectionPermission Permission { get; set; }
    public DateTimeOffset GrantedAtUtc { get; set; }
    public required string GrantedBy { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
    public string? RevokedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public enum MilkCollectionAdjustmentStatus { PendingApproval = 1, Approved = 2, Rejected = 3 }

/// <summary>Settled collection adjustments preserve the original transaction and store a separate audited proposal.</summary>
public sealed class MilkCollectionAdjustment : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid MilkCollectionId { get; set; }
    public required string Reason { get; set; }
    public required string OriginalValuesJson { get; set; }
    public required string ProposedValuesJson { get; set; }
    public byte[] ExpectedCollectionRowVersion { get; set; } = [];
    public MilkCollectionAdjustmentStatus Status { get; set; }
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewNotes { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class MilkCollectionLocationScrubAudit : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid MilkCollectionId { get; set; }
    public DateTimeOffset ScrubbedAtUtc { get; set; }
    public int RetentionDays { get; set; }
}

public enum MilkCollectionCorrectionStatus
{
    PendingApproval = 1,
    Applied = 2,
    Rejected = 3
}

public sealed class MilkCollectionCorrection : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid MilkCollectionId { get; set; }
    public required string Reason { get; set; }
    public required string BeforeValuesJson { get; set; }
    public required string ProposedValuesJson { get; set; }
    public byte[] ExpectedCollectionRowVersion { get; set; } = [];
    public MilkCollectionCorrectionStatus Status { get; set; }
    public required string RequestedBy { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewNotes { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
