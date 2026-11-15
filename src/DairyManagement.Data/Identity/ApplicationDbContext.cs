using System.Reflection;
using System.Security.Cryptography;
using System.Data;
using System.Text;
using System.Text.Json;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Operations;
using DairyManagement.Data.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace DairyManagement.Data.Identity;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, ITenantContext? tenantContext = null,
    IFarmerPortalTenantWriteScope? farmerPortalWriteScope = null, ISaasTenantWriteScope? saasTenantWriteScope = null)
    : IdentityDbContext<ApplicationUser, ApplicationRole, string>(options)
{
    private readonly ITenantContext? _tenantContext = tenantContext;
    private readonly IFarmerPortalTenantWriteScope? _farmerPortalWriteScope = farmerPortalWriteScope;
    private readonly ISaasTenantWriteScope? _saasTenantWriteScope = saasTenantWriteScope;
    private Guid? CurrentTenantId => _tenantContext?.TenantId;
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<SubscriptionPlanVersion> SubscriptionPlanVersions => Set<SubscriptionPlanVersion>();
    public DbSet<SubscriptionPlanPrice> SubscriptionPlanPrices => Set<SubscriptionPlanPrice>();
    public DbSet<SubscriptionPlanFeature> SubscriptionPlanFeatures => Set<SubscriptionPlanFeature>();
    public DbSet<SubscriptionPlanLimit> SubscriptionPlanLimits => Set<SubscriptionPlanLimit>();
    public DbSet<TenantProvisioningRequest> TenantProvisioningRequests => Set<TenantProvisioningRequest>();
    public DbSet<TenantProvisioningHistory> TenantProvisioningHistories => Set<TenantProvisioningHistory>();
    public DbSet<TrialEligibilityRecord> TrialEligibilityRecords => Set<TrialEligibilityRecord>();
    public DbSet<TenantTrial> TenantTrials => Set<TenantTrial>();
    public DbSet<TrialExtensionHistory> TrialExtensionHistories => Set<TrialExtensionHistory>();
    public DbSet<TenantSubscription> TenantSubscriptions => Set<TenantSubscription>();
    public DbSet<SubscriptionBillingCycle> SubscriptionBillingCycles => Set<SubscriptionBillingCycle>();
    public DbSet<TenantEntitlementSnapshot> TenantEntitlementSnapshots => Set<TenantEntitlementSnapshot>();
    public DbSet<TenantUsageCounter> TenantUsageCounters => Set<TenantUsageCounter>();
    public DbSet<TenantStorageUsageArtifact> TenantStorageUsageArtifacts => Set<TenantStorageUsageArtifact>();
    public DbSet<TenantStorageUsageBaseline> TenantStorageUsageBaselines => Set<TenantStorageUsageBaseline>();
    public DbSet<SubscriptionInvoice> SubscriptionInvoices => Set<SubscriptionInvoice>();
    public DbSet<SubscriptionInvoiceLine> SubscriptionInvoiceLines => Set<SubscriptionInvoiceLine>();
    public DbSet<SubscriptionAdjustment> SubscriptionAdjustments => Set<SubscriptionAdjustment>();
    public DbSet<SubscriptionInvoiceTaxComponent> SubscriptionInvoiceTaxComponents => Set<SubscriptionInvoiceTaxComponent>();
    public DbSet<SubscriptionPayment> SubscriptionPayments => Set<SubscriptionPayment>();
    public DbSet<GatewayWebhookEvent> GatewayWebhookEvents => Set<GatewayWebhookEvent>();
    public DbSet<SubscriptionRefund> SubscriptionRefunds => Set<SubscriptionRefund>();
    public DbSet<SubscriptionCreditNote> SubscriptionCreditNotes => Set<SubscriptionCreditNote>();
    public DbSet<PaymentReconciliationRecord> PaymentReconciliationRecords => Set<PaymentReconciliationRecord>();
    public DbSet<SubscriptionCoupon> SubscriptionCoupons => Set<SubscriptionCoupon>();
    public DbSet<SubscriptionCouponRedemption> SubscriptionCouponRedemptions => Set<SubscriptionCouponRedemption>();
    public DbSet<SaasTaxConfiguration> SaasTaxConfigurations => Set<SaasTaxConfiguration>();
    public DbSet<SaasPlatformSettings> SaasPlatformSettings => Set<SaasPlatformSettings>();
    public DbSet<SaasAuditLog> SaasAuditLogs => Set<SaasAuditLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Farmer> Farmers => Set<Farmer>();
    public DbSet<Collector> Collectors => Set<Collector>();
    public DbSet<CollectionRoute> CollectionRoutes => Set<CollectionRoute>();
    public DbSet<Village> Villages => Set<Village>();
    public DbSet<RouteVillage> RouteVillages => Set<RouteVillage>();
    public DbSet<CollectorRouteAssignment> CollectorRouteAssignments => Set<CollectorRouteAssignment>();
    public DbSet<TenantCodeCounter> TenantCodeCounters => Set<TenantCodeCounter>();
    public DbSet<OperationalAuditLog> OperationalAuditLogs => Set<OperationalAuditLog>();
    public DbSet<MilkCollection> MilkCollections => Set<MilkCollection>();
    public DbSet<TenantMilkCollectionSettings> TenantMilkCollectionSettings => Set<TenantMilkCollectionSettings>();
    public DbSet<MilkCollectionCorrection> MilkCollectionCorrections => Set<MilkCollectionCorrection>();
    public DbSet<TenantUserPermissionGrant> TenantUserPermissionGrants => Set<TenantUserPermissionGrant>();
    public DbSet<MilkCollectionAdjustment> MilkCollectionAdjustments => Set<MilkCollectionAdjustment>();
    public DbSet<MilkCollectionLocationScrubAudit> MilkCollectionLocationScrubAudits => Set<MilkCollectionLocationScrubAudit>();
    public DbSet<TenantMilkPricingSettings> TenantMilkPricingSettings => Set<TenantMilkPricingSettings>();
    public DbSet<MilkRateChart> MilkRateCharts => Set<MilkRateChart>();
    public DbSet<MilkRateChartDetail> MilkRateChartDetails => Set<MilkRateChartDetail>();
    public DbSet<MilkPricingHistory> MilkPricingHistories => Set<MilkPricingHistory>();
    public DbSet<FarmerLedgerEntry> FarmerLedgerEntries => Set<FarmerLedgerEntry>();
    public DbSet<FarmerSettlement> FarmerSettlements => Set<FarmerSettlement>();
    public DbSet<FarmerSettlementLine> FarmerSettlementLines => Set<FarmerSettlementLine>();
    public DbSet<FarmerPayment> FarmerPayments => Set<FarmerPayment>();
    public DbSet<FarmerPaymentAdjustment> FarmerPaymentAdjustments => Set<FarmerPaymentAdjustment>();
    public DbSet<FarmerSettlementAddendum> FarmerSettlementAddenda => Set<FarmerSettlementAddendum>();
    public DbSet<FarmerAdvance> FarmerAdvances => Set<FarmerAdvance>();
    public DbSet<FarmerAdvanceDisbursement> FarmerAdvanceDisbursements => Set<FarmerAdvanceDisbursement>();
    public DbSet<FarmerAdvanceRecoveryPlan> FarmerAdvanceRecoveryPlans => Set<FarmerAdvanceRecoveryPlan>();
    public DbSet<FarmerAdvanceRecovery> FarmerAdvanceRecoveries => Set<FarmerAdvanceRecovery>();
    public DbSet<FarmerAdvanceReversalRequest> FarmerAdvanceReversalRequests => Set<FarmerAdvanceReversalRequest>();
    public DbSet<FarmerSettlementReversal> FarmerSettlementReversals => Set<FarmerSettlementReversal>();
    public DbSet<InventoryCategory> InventoryCategories => Set<InventoryCategory>();
    public DbSet<InventoryProduct> InventoryProducts => Set<InventoryProduct>();
    public DbSet<InventoryProductUnit> InventoryProductUnits => Set<InventoryProductUnit>();
    public DbSet<InventorySupplier> InventorySuppliers => Set<InventorySupplier>();
    public DbSet<InventoryPurchase> InventoryPurchases => Set<InventoryPurchase>();
    public DbSet<InventoryPurchaseLine> InventoryPurchaseLines => Set<InventoryPurchaseLine>();
    public DbSet<InventoryPurchaseReturn> InventoryPurchaseReturns => Set<InventoryPurchaseReturn>();
    public DbSet<InventoryPurchaseReturnLine> InventoryPurchaseReturnLines => Set<InventoryPurchaseReturnLine>();
    public DbSet<InventoryBatch> InventoryBatches => Set<InventoryBatch>();
    public DbSet<InventoryStockBalance> InventoryStockBalances => Set<InventoryStockBalance>();
    public DbSet<InventoryStockMovement> InventoryStockMovements => Set<InventoryStockMovement>();
    public DbSet<InventorySale> InventorySales => Set<InventorySale>();
    public DbSet<InventorySaleLine> InventorySaleLines => Set<InventorySaleLine>();
    public DbSet<InventorySalesReturn> InventorySalesReturns => Set<InventorySalesReturn>();
    public DbSet<InventorySalesReturnLine> InventorySalesReturnLines => Set<InventorySalesReturnLine>();
    public DbSet<FarmerCreditTransaction> FarmerCreditTransactions => Set<FarmerCreditTransaction>();
    public DbSet<FarmerCreditRecovery> FarmerCreditRecoveries => Set<FarmerCreditRecovery>();
    public DbSet<FarmerCreditRecoveryAllocation> FarmerCreditRecoveryAllocations => Set<FarmerCreditRecoveryAllocation>();
    public DbSet<TenantQualityConfiguration> TenantQualityConfigurations => Set<TenantQualityConfiguration>();
    public DbSet<MilkQualityStandard> MilkQualityStandards => Set<MilkQualityStandard>();
    public DbSet<MilkQualitySample> MilkQualitySamples => Set<MilkQualitySample>();
    public DbSet<MilkQualityTestAttempt> MilkQualityTestAttempts => Set<MilkQualityTestAttempt>();
    public DbSet<MilkAdulterationTest> MilkAdulterationTests => Set<MilkAdulterationTest>();
    public DbSet<MilkQualityRetestRequest> MilkQualityRetestRequests => Set<MilkQualityRetestRequest>();
    public DbSet<MilkQualityRetestHistory> MilkQualityRetestHistories => Set<MilkQualityRetestHistory>();
    public DbSet<MilkQualityDecision> MilkQualityDecisions => Set<MilkQualityDecision>();
    public DbSet<MilkQualityDecisionAllocation> MilkQualityDecisionAllocations => Set<MilkQualityDecisionAllocation>();
    public DbSet<MilkQualityPriceSegment> MilkQualityPriceSegments => Set<MilkQualityPriceSegment>();
    public DbSet<ChillingCentre> ChillingCentres => Set<ChillingCentre>();
    public DbSet<ChillingCentreUserAssignment> ChillingCentreUserAssignments => Set<ChillingCentreUserAssignment>();
    public DbSet<MilkStorageTank> MilkStorageTanks => Set<MilkStorageTank>();
    public DbSet<TenantChillingSettings> TenantChillingSettings => Set<TenantChillingSettings>();
    public DbSet<MilkReceipt> MilkReceipts => Set<MilkReceipt>();
    public DbSet<MilkReceiptSource> MilkReceiptSources => Set<MilkReceiptSource>();
    public DbSet<MilkBatch> MilkBatches => Set<MilkBatch>();
    public DbSet<MilkBatchSource> MilkBatchSources => Set<MilkBatchSource>();
    public DbSet<MilkBatchMixingEvent> MilkBatchMixingEvents => Set<MilkBatchMixingEvent>();
    public DbSet<MilkBatchMixingInput> MilkBatchMixingInputs => Set<MilkBatchMixingInput>();
    public DbSet<MilkStockMovement> MilkStockMovements => Set<MilkStockMovement>();
    public DbSet<MilkTransfer> MilkTransfers => Set<MilkTransfer>();
    public DbSet<MilkTransferLine> MilkTransferLines => Set<MilkTransferLine>();
    public DbSet<MilkDispatch> MilkDispatches => Set<MilkDispatch>();
    public DbSet<MilkDispatchLine> MilkDispatchLines => Set<MilkDispatchLine>();
    public DbSet<TankTemperatureReading> TankTemperatureReadings => Set<TankTemperatureReading>();
    public DbSet<TankMaintenanceRecord> TankMaintenanceRecords => Set<TankMaintenanceRecord>();
    public DbSet<TankCleaningRecord> TankCleaningRecords => Set<TankCleaningRecord>();
    public DbSet<MilkStockAdjustment> MilkStockAdjustments => Set<MilkStockAdjustment>();
    public DbSet<Worker> Workers => Set<Worker>();
    public DbSet<WorkerWorksiteAssignment> WorkerWorksiteAssignments => Set<WorkerWorksiteAssignment>();
    public DbSet<WorkShift> WorkShifts => Set<WorkShift>();
    public DbSet<WorkerShiftAssignment> WorkerShiftAssignments => Set<WorkerShiftAssignment>();
    public DbSet<WorkerShiftOccurrence> WorkerShiftOccurrences => Set<WorkerShiftOccurrence>();
    public DbSet<TenantWorkforceSettings> TenantWorkforceSettings => Set<TenantWorkforceSettings>();
    public DbSet<WorkerAttendance> WorkerAttendances => Set<WorkerAttendance>();
    public DbSet<WorkerAttendanceEvent> WorkerAttendanceEvents => Set<WorkerAttendanceEvent>();
    public DbSet<WorkerAttendanceLocationScrubAudit> WorkerAttendanceLocationScrubAudits => Set<WorkerAttendanceLocationScrubAudit>();
    public DbSet<WorkerAttendanceCorrectionRequest> WorkerAttendanceCorrectionRequests => Set<WorkerAttendanceCorrectionRequest>();
    public DbSet<WorkerLeaveType> WorkerLeaveTypes => Set<WorkerLeaveType>();
    public DbSet<WorkerLeaveRequest> WorkerLeaveRequests => Set<WorkerLeaveRequest>();
    public DbSet<WorkerLeaveBalanceEntry> WorkerLeaveBalanceEntries => Set<WorkerLeaveBalanceEntry>();
    public DbSet<WorkerHoliday> WorkerHolidays => Set<WorkerHoliday>();
    public DbSet<WorkerOvertimeRequest> WorkerOvertimeRequests => Set<WorkerOvertimeRequest>();
    public DbSet<WorkerIncentiveRule> WorkerIncentiveRules => Set<WorkerIncentiveRule>();
    public DbSet<WorkerIncentiveCalculation> WorkerIncentiveCalculations => Set<WorkerIncentiveCalculation>();
    public DbSet<WorkerIncentiveCalculationLine> WorkerIncentiveCalculationLines => Set<WorkerIncentiveCalculationLine>();
    public DbSet<WorkerCollectionIncentiveExclusion> WorkerCollectionIncentiveExclusions => Set<WorkerCollectionIncentiveExclusion>();
    public DbSet<WorkerIncentiveAdjustment> WorkerIncentiveAdjustments => Set<WorkerIncentiveAdjustment>();
    public DbSet<WorkerCompensationRateHistory> WorkerCompensationRateHistory => Set<WorkerCompensationRateHistory>();
    public DbSet<WorkerPayrollPeriod> WorkerPayrollPeriods => Set<WorkerPayrollPeriod>();
    public DbSet<WorkerPayrollApproval> WorkerPayrollApprovals => Set<WorkerPayrollApproval>();
    public DbSet<WorkerPayrollLine> WorkerPayrollLines => Set<WorkerPayrollLine>();
    public DbSet<WorkerPayrollAdjustment> WorkerPayrollAdjustments => Set<WorkerPayrollAdjustment>();
    public DbSet<WorkerPayrollPayment> WorkerPayrollPayments => Set<WorkerPayrollPayment>();
    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();
    public DbSet<ExpenseVehicle> ExpenseVehicles => Set<ExpenseVehicle>();
    public DbSet<DairyExpense> DairyExpenses => Set<DairyExpense>();
    public DbSet<ExpenseAllocation> ExpenseAllocations => Set<ExpenseAllocation>();
    public DbSet<ExpenseApprovalHistory> ExpenseApprovalHistories => Set<ExpenseApprovalHistory>();
    public DbSet<ExpenseAdjustment> ExpenseAdjustments => Set<ExpenseAdjustment>();
    public DbSet<ExpensePayment> ExpensePayments => Set<ExpensePayment>();
    public DbSet<ExpensePaymentReversal> ExpensePaymentReversals => Set<ExpensePaymentReversal>();
    public DbSet<ExpenseAttachment> ExpenseAttachments => Set<ExpenseAttachment>();
    public DbSet<ExpenseReceiptPolicy> ExpenseReceiptPolicies => Set<ExpenseReceiptPolicy>();
    public DbSet<RecurringExpenseSchedule> RecurringExpenseSchedules => Set<RecurringExpenseSchedule>();
    public DbSet<RecurringExpenseOccurrence> RecurringExpenseOccurrences => Set<RecurringExpenseOccurrence>();
    public DbSet<ExpenseBudget> ExpenseBudgets => Set<ExpenseBudget>();
    public DbSet<ExpenseBudgetLine> ExpenseBudgetLines => Set<ExpenseBudgetLine>();
    public DbSet<ExpenseBudgetRevision> ExpenseBudgetRevisions => Set<ExpenseBudgetRevision>();
    public DbSet<ExpenseReportFinalization> ExpenseReportFinalizations => Set<ExpenseReportFinalization>();
    public DbSet<TenantExpenseSettings> TenantExpenseSettings => Set<TenantExpenseSettings>();
    public DbSet<BeneficiaryBankAccount> BeneficiaryBankAccounts => Set<BeneficiaryBankAccount>();
    public DbSet<BeneficiaryBankAccountHistory> BeneficiaryBankAccountHistory => Set<BeneficiaryBankAccountHistory>();
    public DbSet<TenantBankPaymentSettings> TenantBankPaymentSettings => Set<TenantBankPaymentSettings>();
    public DbSet<BankPaymentBatch> BankPaymentBatches => Set<BankPaymentBatch>();
    public DbSet<BankPaymentBatchItem> BankPaymentBatchItems => Set<BankPaymentBatchItem>();
    public DbSet<BankPaymentApprovalHistory> BankPaymentApprovalHistory => Set<BankPaymentApprovalHistory>();
    public DbSet<BankExportTemplate> BankExportTemplates => Set<BankExportTemplate>();
    public DbSet<BankExportTemplateVersion> BankExportTemplateVersions => Set<BankExportTemplateVersion>();
    public DbSet<BankPaymentArtifact> BankPaymentArtifacts => Set<BankPaymentArtifact>();
    public DbSet<BankSubmissionRecord> BankSubmissionRecords => Set<BankSubmissionRecord>();
    public DbSet<BankPaymentResponseImport> BankPaymentResponseImports => Set<BankPaymentResponseImport>();
    public DbSet<BankPaymentResponseRow> BankPaymentResponseRows => Set<BankPaymentResponseRow>();
    public DbSet<BankPaymentReconciliation> BankPaymentReconciliations => Set<BankPaymentReconciliation>();
    public DbSet<BankPaymentLateConfirmation> BankPaymentLateConfirmations => Set<BankPaymentLateConfirmation>();
    public DbSet<FarmerPortalAccount> FarmerPortalAccounts => Set<FarmerPortalAccount>();
    public DbSet<FarmerPortalMembership> FarmerPortalMemberships => Set<FarmerPortalMembership>();
    public DbSet<FarmerPortalInvitation> FarmerPortalInvitations => Set<FarmerPortalInvitation>();
    public DbSet<FarmerPortalOtpChallenge> FarmerPortalOtpChallenges => Set<FarmerPortalOtpChallenge>();
    public DbSet<FarmerPortalSession> FarmerPortalSessions => Set<FarmerPortalSession>();
    public DbSet<FarmerPortalSecurityEvent> FarmerPortalSecurityEvents => Set<FarmerPortalSecurityEvent>();
    public DbSet<FarmerPortalMobileChangeRequest> FarmerPortalMobileChangeRequests => Set<FarmerPortalMobileChangeRequest>();
    public DbSet<FarmerPortalMobileChangeApproval> FarmerPortalMobileChangeApprovals => Set<FarmerPortalMobileChangeApproval>();
    public DbSet<FarmerPortalOutboxEvent> FarmerPortalOutboxEvents => Set<FarmerPortalOutboxEvent>();
    public DbSet<FarmerPortalNotification> FarmerPortalNotifications => Set<FarmerPortalNotification>();
    public DbSet<FarmerPortalNotificationPreference> FarmerPortalNotificationPreferences => Set<FarmerPortalNotificationPreference>();
    public DbSet<FarmerSupportTicket> FarmerSupportTickets => Set<FarmerSupportTicket>();
    public DbSet<FarmerSupportTicketMessage> FarmerSupportTicketMessages => Set<FarmerSupportTicketMessage>();
    public DbSet<FarmerSupportTicketStatusHistory> FarmerSupportTicketStatusHistory => Set<FarmerSupportTicketStatusHistory>();
    public DbSet<FarmerSettlementSlipArtifact> FarmerSettlementSlipArtifacts => Set<FarmerSettlementSlipArtifact>();
    public DbSet<Animal> Animals => Set<Animal>();
    public DbSet<AnimalBreed> AnimalBreeds => Set<AnimalBreed>();
    public DbSet<AnimalIdentification> AnimalIdentifications => Set<AnimalIdentification>();
    public DbSet<AnimalPhoto> AnimalPhotos => Set<AnimalPhoto>();
    public DbSet<AnimalOwnershipHistory> AnimalOwnershipHistory => Set<AnimalOwnershipHistory>();
    public DbSet<VeterinaryProfessional> VeterinaryProfessionals => Set<VeterinaryProfessional>();
    public DbSet<AnimalHealthRecord> AnimalHealthRecords => Set<AnimalHealthRecord>();
    public DbSet<AnimalHealthAmendment> AnimalHealthAmendments => Set<AnimalHealthAmendment>();
    public DbSet<AnimalHealthAttachment> AnimalHealthAttachments => Set<AnimalHealthAttachment>();
    public DbSet<AnimalCareSchedule> AnimalCareSchedules => Set<AnimalCareSchedule>();
    public DbSet<AnimalVaccinationRecord> AnimalVaccinationRecords => Set<AnimalVaccinationRecord>();
    public DbSet<AnimalDewormingRecord> AnimalDewormingRecords => Set<AnimalDewormingRecord>();
    public DbSet<AnimalTreatment> AnimalTreatments => Set<AnimalTreatment>();
    public DbSet<AnimalTreatmentMedicine> AnimalTreatmentMedicines => Set<AnimalTreatmentMedicine>();
    public DbSet<AnimalMedicineAdministration> AnimalMedicineAdministrations => Set<AnimalMedicineAdministration>();
    public DbSet<MilkWithdrawalRestriction> MilkWithdrawalRestrictions => Set<MilkWithdrawalRestriction>();
    public DbSet<MilkWithdrawalReview> MilkWithdrawalReviews => Set<MilkWithdrawalReview>();
    public DbSet<RestrictedMilkDeclaration> RestrictedMilkDeclarations => Set<RestrictedMilkDeclaration>();
    public DbSet<AnimalMilkProductionRecord> AnimalMilkProductionRecords => Set<AnimalMilkProductionRecord>();
    public DbSet<MilkWithdrawalBatchLink> MilkWithdrawalBatchLinks => Set<MilkWithdrawalBatchLink>();
    public DbSet<AnimalBreedingEvent> AnimalBreedingEvents => Set<AnimalBreedingEvent>();
    public DbSet<AnimalInseminationRecord> AnimalInseminationRecords => Set<AnimalInseminationRecord>();
    public DbSet<AnimalPregnancyCheck> AnimalPregnancyChecks => Set<AnimalPregnancyCheck>();
    public DbSet<AnimalCalvingRecord> AnimalCalvingRecords => Set<AnimalCalvingRecord>();
    public DbSet<AnimalLactationRecord> AnimalLactationRecords => Set<AnimalLactationRecord>();
    public DbSet<AnimalHealthAlert> AnimalHealthAlerts => Set<AnimalHealthAlert>();
    public DbSet<AnimalHealthAlertRead> AnimalHealthAlertReads => Set<AnimalHealthAlertRead>();
    public DbSet<AnimalHealthNotificationPreference> AnimalHealthNotificationPreferences => Set<AnimalHealthNotificationPreference>();
    public DbSet<AnimalRecordCorrectionRequest> AnimalRecordCorrectionRequests => Set<AnimalRecordCorrectionRequest>();
    public DbSet<AnimalRecordCorrectionStatusHistory> AnimalRecordCorrectionStatusHistory => Set<AnimalRecordCorrectionStatusHistory>();
    public DbSet<DistributionCustomer> DistributionCustomers => Set<DistributionCustomer>();
    public DbSet<TenantDistributionSettings> TenantDistributionSettings => Set<TenantDistributionSettings>();
    public DbSet<DistributionCustomerAddress> DistributionCustomerAddresses => Set<DistributionCustomerAddress>();
    public DbSet<MilkProduct> MilkProducts => Set<MilkProduct>();
    public DbSet<CustomerSellingRate> CustomerSellingRates => Set<CustomerSellingRate>();
    public DbSet<SellingRateApprovalHistory> SellingRateApprovalHistories => Set<SellingRateApprovalHistory>();
    public DbSet<DistributionTaxRule> DistributionTaxRules => Set<DistributionTaxRule>();
    public DbSet<DistributionTaxRuleComponent> DistributionTaxRuleComponents => Set<DistributionTaxRuleComponent>();
    public DbSet<CustomerOrder> CustomerOrders => Set<CustomerOrder>();
    public DbSet<CustomerOrderItem> CustomerOrderItems => Set<CustomerOrderItem>();
    public DbSet<RecurringCustomerOrder> RecurringCustomerOrders => Set<RecurringCustomerOrder>();
    public DbSet<RecurringCustomerOrderItem> RecurringCustomerOrderItems => Set<RecurringCustomerOrderItem>();
    public DbSet<RecurringOrderGeneration> RecurringOrderGenerations => Set<RecurringOrderGeneration>();
    public DbSet<DeliveryRoute> DeliveryRoutes => Set<DeliveryRoute>();
    public DbSet<DeliveryRouteStop> DeliveryRouteStops => Set<DeliveryRouteStop>();
    public DbSet<DistributionVehicleProfile> DistributionVehicleProfiles => Set<DistributionVehicleProfile>();
    public DbSet<DeliveryRouteAssignment> DeliveryRouteAssignments => Set<DeliveryRouteAssignment>();
    public DbSet<DistributionDispatch> DistributionDispatches => Set<DistributionDispatch>();
    public DbSet<DistributionDispatchItem> DistributionDispatchItems => Set<DistributionDispatchItem>();
    public DbSet<DistributionStockReservation> DistributionStockReservations => Set<DistributionStockReservation>();
    public DbSet<DeliveryConfirmation> DeliveryConfirmations => Set<DeliveryConfirmation>();
    public DbSet<DeliveryConfirmationItem> DeliveryConfirmationItems => Set<DeliveryConfirmationItem>();
    public DbSet<DeliveryProof> DeliveryProofs => Set<DeliveryProof>();
    public DbSet<DeliveryStatusHistory> DeliveryStatusHistories => Set<DeliveryStatusHistory>();
    public DbSet<MilkReturn> MilkReturns => Set<MilkReturn>();
    public DbSet<MilkReturnItem> MilkReturnItems => Set<MilkReturnItem>();
    public DbSet<ReturnQualityInspection> ReturnQualityInspections => Set<ReturnQualityInspection>();
    public DbSet<ReturnQualityInspectionAssay> ReturnQualityInspectionAssays => Set<ReturnQualityInspectionAssay>();
    public DbSet<DistributionWastage> DistributionWastages => Set<DistributionWastage>();
    public DbSet<CustomerInvoice> CustomerInvoices => Set<CustomerInvoice>();
    public DbSet<CustomerInvoiceItem> CustomerInvoiceItems => Set<CustomerInvoiceItem>();
    public DbSet<CustomerInvoiceItemTaxComponent> CustomerInvoiceItemTaxComponents => Set<CustomerInvoiceItemTaxComponent>();
    public DbSet<CustomerCreditNote> CustomerCreditNotes => Set<CustomerCreditNote>();
    public DbSet<CustomerPayment> CustomerPayments => Set<CustomerPayment>();
    public DbSet<CustomerPaymentAllocation> CustomerPaymentAllocations => Set<CustomerPaymentAllocation>();
    public DbSet<CustomerPaymentReversal> CustomerPaymentReversals => Set<CustomerPaymentReversal>();
    public DbSet<CustomerPaymentReversalAllocation> CustomerPaymentReversalAllocations => Set<CustomerPaymentReversalAllocation>();
    public DbSet<CustomerReceivableLedger> CustomerReceivableLedger => Set<CustomerReceivableLedger>();
    public DbSet<CustomerCreditOverride> CustomerCreditOverrides => Set<CustomerCreditOverride>();
    public DbSet<PermissionDefinition> PermissionDefinitions => Set<PermissionDefinition>();
    public DbSet<TenantRole> TenantRoles => Set<TenantRole>();
    public DbSet<TenantRolePermission> TenantRolePermissions => Set<TenantRolePermission>();
    public DbSet<TenantUserPermissionOverride> TenantUserPermissionOverrides => Set<TenantUserPermissionOverride>();
    public DbSet<PermissionChangeRequest> PermissionChangeRequests => Set<PermissionChangeRequest>();
    public DbSet<PermissionChangeHistory> PermissionChangeHistories => Set<PermissionChangeHistory>();
    public DbSet<RoleAssignmentHistory> RoleAssignmentHistories => Set<RoleAssignmentHistory>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<AuditEventDetail> AuditEventDetails => Set<AuditEventDetail>();
    public DbSet<AuditIntegrityRecord> AuditIntegrityRecords => Set<AuditIntegrityRecord>();
    public DbSet<AuditOutbox> AuditOutbox => Set<AuditOutbox>();
    public DbSet<AuditExportRecord> AuditExportRecords => Set<AuditExportRecord>();
    public DbSet<ApprovalPolicy> ApprovalPolicies => Set<ApprovalPolicy>();
    public DbSet<ApprovalPolicyVersion> ApprovalPolicyVersions => Set<ApprovalPolicyVersion>();
    public DbSet<ApprovalRequest> ApprovalRequests => Set<ApprovalRequest>();
    public DbSet<ApprovalStep> ApprovalSteps => Set<ApprovalStep>();
    public DbSet<ApprovalDecision> ApprovalDecisions => Set<ApprovalDecision>();
    public DbSet<ApprovalHistory> ApprovalHistories => Set<ApprovalHistory>();
    public DbSet<SecurityEvent> SecurityEvents => Set<SecurityEvent>();
    public DbSet<SecurityPolicy> SecurityPolicies => Set<SecurityPolicy>();
    public DbSet<SecurityAlert> SecurityAlerts => Set<SecurityAlert>();
    public DbSet<SecurityAlertReview> SecurityAlertReviews => Set<SecurityAlertReview>();
    public DbSet<SecurityNotificationPreference> SecurityNotificationPreferences => Set<SecurityNotificationPreference>();
    public DbSet<PlatformSupportAccessRequest> PlatformSupportAccessRequests => Set<PlatformSupportAccessRequest>();
    public DbSet<DataRetentionPolicy> DataRetentionPolicies => Set<DataRetentionPolicy>();
    public DbSet<LegalHoldRecord> LegalHoldRecords => Set<LegalHoldRecord>();
    public DbSet<RetentionExecutionHistory> RetentionExecutionHistories => Set<RetentionExecutionHistory>();
    public DbSet<ComplianceControl> ComplianceControls => Set<ComplianceControl>();
    public DbSet<TenantComplianceControl> TenantComplianceControls => Set<TenantComplianceControl>();
    public DbSet<ComplianceEvidence> ComplianceEvidence => Set<ComplianceEvidence>();
    public DbSet<ComplianceReview> ComplianceReviews => Set<ComplianceReview>();
    public DbSet<ComplianceFinding> ComplianceFindings => Set<ComplianceFinding>();
    public DbSet<ComplianceRemediation> ComplianceRemediations => Set<ComplianceRemediation>();
    public DbSet<BackupJobRecord> BackupJobRecords => Set<BackupJobRecord>();
    public DbSet<BackupVerification> BackupVerifications => Set<BackupVerification>();
    public DbSet<RestoreTestRecord> RestoreTestRecords => Set<RestoreTestRecord>();
    public DbSet<RecoveryIncident> RecoveryIncidents => Set<RecoveryIncident>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        // This application has no passkey workflow or passkey migration. Keep these types
        // out of the model explicitly so provider-specific conventions cannot orphan the JSON payload.
        builder.Ignore<IdentityUserPasskey<string>>();
        builder.Ignore<IdentityPasskeyData>();
        builder.Entity<Tenant>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.DairyName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.TenantCode).HasMaxLength(20).IsRequired();
            entity.Property(x => x.OwnerName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.MobileNumber).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(256);
            entity.Property(x => x.TaxRegistrationNumber).HasMaxLength(32);
            entity.Property(x => x.RowVersion).HasMaxLength(8);
            entity.Property(x => x.LedgerGoLiveAtUtc).IsRequired();
            entity.HasIndex(x => x.TenantCode).IsUnique();
            entity.HasIndex(x => x.IsActive);
        });
        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(x => x.FullName).HasMaxLength(160).IsRequired();
            entity.HasIndex(x => x.TenantId);
            entity.Property(x => x.TenantMembershipKey).IsRequired();
            entity.HasAlternateKey(x => new { x.Id, x.TenantMembershipKey });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        });
        builder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.UserId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasIndex(x => new { x.UserId, x.ExpiresAt });
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<RefreshToken>().WithMany().HasForeignKey(x => x.ReplacedByTokenId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<FarmerPortalSession>().WithMany().HasForeignKey(x => x.FarmerPortalSessionId)
                .OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        });
        builder.Entity<ApplicationRole>().Property(x => x.Description).HasMaxLength(500);
        ConfigureSecurityComplianceModel(builder);
        builder.ApplyConfiguration(new DairyManagement.Data.Farmers.FarmerConfiguration());
        builder.ApplyConfiguration(new CollectorConfiguration());
        builder.ApplyConfiguration(new CollectionRouteConfiguration());
        builder.ApplyConfiguration(new VillageConfiguration());
        builder.ApplyConfiguration(new RouteVillageConfiguration());
        builder.ApplyConfiguration(new CollectorRouteAssignmentConfiguration());
        builder.ApplyConfiguration(new TenantCodeCounterConfiguration());
        builder.ApplyConfiguration(new OperationalAuditLogConfiguration());
        builder.ApplyConfiguration(new MilkCollectionConfiguration());
        builder.ApplyConfiguration(new TenantMilkCollectionSettingsConfiguration());
        builder.ApplyConfiguration(new MilkCollectionCorrectionConfiguration());
        builder.ApplyConfiguration(new TenantUserPermissionGrantConfiguration());
        builder.ApplyConfiguration(new MilkCollectionAdjustmentConfiguration());
        builder.ApplyConfiguration(new MilkCollectionLocationScrubAuditConfiguration());
        builder.ApplyConfiguration(new TenantMilkPricingSettingsConfiguration());
        builder.ApplyConfiguration(new MilkRateChartConfiguration());
        builder.ApplyConfiguration(new MilkRateChartDetailConfiguration());
        builder.ApplyConfiguration(new MilkPricingHistoryConfiguration());
        builder.ApplyConfiguration(new FarmerLedgerEntryConfiguration());
        builder.ApplyConfiguration(new FarmerSettlementConfiguration());
        builder.ApplyConfiguration(new FarmerSettlementLineConfiguration());
        builder.ApplyConfiguration(new FarmerPaymentConfiguration());
        builder.ApplyConfiguration(new FarmerPaymentAdjustmentConfiguration());
        builder.ApplyConfiguration(new FarmerSettlementAddendumConfiguration());
        builder.ApplyConfiguration(new FarmerAdvanceConfiguration());
        builder.ApplyConfiguration(new FarmerAdvanceDisbursementConfiguration());
        builder.ApplyConfiguration(new FarmerAdvanceRecoveryPlanConfiguration());
        builder.ApplyConfiguration(new FarmerAdvanceRecoveryConfiguration());
        builder.ApplyConfiguration(new FarmerAdvanceReversalRequestConfiguration());
        builder.ApplyConfiguration(new FarmerSettlementReversalConfiguration());
        builder.ApplyConfiguration(new InventoryCategoryConfiguration());
        builder.ApplyConfiguration(new InventoryProductConfiguration());
        builder.ApplyConfiguration(new InventoryProductUnitConfiguration());
        builder.ApplyConfiguration(new InventorySupplierConfiguration());
        builder.ApplyConfiguration(new InventoryPurchaseConfiguration());
        builder.ApplyConfiguration(new InventoryPurchaseLineConfiguration());
        builder.ApplyConfiguration(new InventoryPurchaseReturnConfiguration());
        builder.ApplyConfiguration(new InventoryPurchaseReturnLineConfiguration());
        builder.ApplyConfiguration(new InventoryBatchConfiguration());
        builder.ApplyConfiguration(new InventoryStockBalanceConfiguration());
        builder.ApplyConfiguration(new InventoryStockMovementConfiguration());
        builder.ApplyConfiguration(new InventorySaleConfiguration());
        builder.ApplyConfiguration(new InventorySaleLineConfiguration());
        builder.ApplyConfiguration(new InventorySalesReturnConfiguration());
        builder.ApplyConfiguration(new InventorySalesReturnLineConfiguration());
        builder.ApplyConfiguration(new FarmerCreditTransactionConfiguration());
        builder.ApplyConfiguration(new FarmerCreditRecoveryConfiguration());
        builder.ApplyConfiguration(new FarmerCreditRecoveryAllocationConfiguration());
        builder.ApplyConfiguration(new TenantQualityConfigurationEntityConfiguration());
        builder.ApplyConfiguration(new MilkQualityStandardConfiguration());
        builder.ApplyConfiguration(new MilkQualitySampleConfiguration());
        builder.ApplyConfiguration(new MilkQualityTestAttemptConfiguration());
        builder.ApplyConfiguration(new MilkAdulterationTestConfiguration());
        builder.ApplyConfiguration(new MilkQualityRetestRequestConfiguration());
        builder.ApplyConfiguration(new MilkQualityRetestHistoryConfiguration());
        builder.ApplyConfiguration(new MilkQualityDecisionConfiguration());
        builder.ApplyConfiguration(new MilkQualityDecisionAllocationConfiguration());
        builder.ApplyConfiguration(new MilkQualityPriceSegmentConfiguration());
        builder.ApplyConfiguration(new ChillingCentreConfiguration());
        builder.ApplyConfiguration(new ChillingCentreUserAssignmentConfiguration());
        builder.ApplyConfiguration(new MilkStorageTankConfiguration());
        builder.ApplyConfiguration(new TenantChillingSettingsConfiguration());
        builder.ApplyConfiguration(new MilkReceiptConfiguration());
        builder.ApplyConfiguration(new MilkReceiptSourceConfiguration());
        builder.ApplyConfiguration(new MilkBatchConfiguration());
        builder.ApplyConfiguration(new MilkBatchSourceConfiguration());
        builder.ApplyConfiguration(new MilkBatchMixingEventConfiguration());
        builder.ApplyConfiguration(new MilkBatchMixingInputConfiguration());
        builder.ApplyConfiguration(new MilkStockMovementConfiguration());
        builder.ApplyConfiguration(new MilkTransferConfiguration());
        builder.ApplyConfiguration(new MilkTransferLineConfiguration());
        builder.ApplyConfiguration(new MilkDispatchConfiguration());
        builder.ApplyConfiguration(new MilkDispatchLineConfiguration());
        builder.ApplyConfiguration(new TankTemperatureReadingConfiguration());
        builder.ApplyConfiguration(new TankMaintenanceConfiguration());
        builder.ApplyConfiguration(new TankCleaningConfiguration());
        builder.ApplyConfiguration(new MilkStockAdjustmentConfiguration());
        builder.ApplyConfiguration(new WorkerConfiguration());
        builder.ApplyConfiguration(new WorkerWorksiteAssignmentConfiguration());
        builder.ApplyConfiguration(new WorkShiftConfiguration());
        builder.ApplyConfiguration(new WorkerShiftAssignmentConfiguration());
        builder.ApplyConfiguration(new WorkerShiftOccurrenceConfiguration());
        builder.ApplyConfiguration(new TenantWorkforceSettingsConfiguration());
        builder.ApplyConfiguration(new WorkerAttendanceConfiguration());
        builder.ApplyConfiguration(new WorkerAttendanceEventConfiguration());
        builder.ApplyConfiguration(new WorkerAttendanceLocationScrubAuditConfiguration());
        builder.ApplyConfiguration(new WorkerAttendanceCorrectionConfiguration());
        builder.ApplyConfiguration(new WorkerLeaveConfiguration());
        builder.ApplyConfiguration(new WorkerLeaveRequestConfiguration());
        builder.ApplyConfiguration(new WorkerLeaveBalanceEntryConfiguration());
        builder.ApplyConfiguration(new WorkerHolidayConfiguration());
        builder.ApplyConfiguration(new WorkerOvertimeConfiguration());
        builder.ApplyConfiguration(new WorkerIncentiveConfiguration());
        builder.ApplyConfiguration(new WorkerIncentiveCalculationConfiguration());
        builder.ApplyConfiguration(new WorkerIncentiveCalculationLineConfiguration());
        builder.ApplyConfiguration(new WorkerCollectionIncentiveExclusionConfiguration());
        builder.ApplyConfiguration(new WorkerIncentiveAdjustmentConfiguration());
        builder.ApplyConfiguration(new WorkerCompensationConfiguration());
        builder.ApplyConfiguration(new WorkerPayrollConfiguration());
        builder.ApplyConfiguration(new WorkerPayrollApprovalConfiguration());
        builder.ApplyConfiguration(new WorkerPayrollLineConfiguration());
        builder.ApplyConfiguration(new WorkerPayrollAdjustmentConfiguration());
        builder.ApplyConfiguration(new WorkerPayrollPaymentConfiguration());
        builder.ApplyConfiguration(new ExpenseCategoryConfiguration());
        builder.ApplyConfiguration(new ExpenseVehicleConfiguration());
        builder.ApplyConfiguration(new DairyExpenseConfiguration());
        builder.ApplyConfiguration(new ExpenseAllocationConfiguration());
        builder.ApplyConfiguration(new ExpenseApprovalHistoryConfiguration());
        builder.ApplyConfiguration(new ExpenseAdjustmentConfiguration());
        builder.ApplyConfiguration(new ExpensePaymentConfiguration());
        builder.ApplyConfiguration(new ExpensePaymentReversalConfiguration());
        builder.ApplyConfiguration(new ExpenseAttachmentConfiguration());
        builder.ApplyConfiguration(new ExpenseReceiptPolicyConfiguration());
        builder.ApplyConfiguration(new RecurringExpenseScheduleConfiguration());
        builder.ApplyConfiguration(new RecurringExpenseOccurrenceConfiguration());
        builder.ApplyConfiguration(new ExpenseBudgetConfiguration());
        builder.ApplyConfiguration(new ExpenseBudgetLineConfiguration());
        builder.ApplyConfiguration(new ExpenseBudgetRevisionConfiguration());
        builder.ApplyConfiguration(new ExpenseReportFinalizationConfiguration());
        builder.ApplyConfiguration(new TenantExpenseSettingsConfiguration());
        builder.ApplyConfiguration(new BeneficiaryBankAccountConfiguration());
        builder.ApplyConfiguration(new BeneficiaryBankAccountHistoryConfiguration());
        builder.ApplyConfiguration(new TenantBankPaymentSettingsConfiguration());
        builder.ApplyConfiguration(new BankPaymentBatchConfiguration());
        builder.ApplyConfiguration(new BankPaymentBatchItemConfiguration());
        builder.ApplyConfiguration(new BankPaymentApprovalHistoryConfiguration());
        builder.ApplyConfiguration(new BankExportTemplateConfiguration());
        builder.ApplyConfiguration(new BankExportTemplateVersionConfiguration());
        builder.ApplyConfiguration(new BankPaymentArtifactConfiguration());
        builder.ApplyConfiguration(new BankSubmissionRecordConfiguration());
        builder.ApplyConfiguration(new BankPaymentResponseImportConfiguration());
        builder.ApplyConfiguration(new BankPaymentResponseRowConfiguration());
        builder.ApplyConfiguration(new BankPaymentReconciliationConfiguration());
        builder.ApplyConfiguration(new BankPaymentLateConfirmationConfiguration());
        builder.ApplyConfiguration(new FarmerPortalAccountConfiguration());
        builder.ApplyConfiguration(new FarmerPortalMembershipConfiguration());
        builder.ApplyConfiguration(new FarmerPortalInvitationConfiguration());
        builder.ApplyConfiguration(new FarmerPortalOtpChallengeConfiguration());
        builder.ApplyConfiguration(new FarmerPortalSessionConfiguration());
        builder.ApplyConfiguration(new FarmerPortalSecurityEventConfiguration());
        builder.ApplyConfiguration(new FarmerPortalMobileChangeConfiguration());
        builder.ApplyConfiguration(new FarmerPortalMobileChangeApprovalConfiguration());
        builder.ApplyConfiguration(new FarmerPortalOutboxConfiguration());
        builder.ApplyConfiguration(new FarmerPortalNotificationConfiguration());
        builder.ApplyConfiguration(new FarmerPortalNotificationPreferenceConfiguration());
        builder.ApplyConfiguration(new FarmerSupportTicketConfiguration());
        builder.ApplyConfiguration(new FarmerSupportTicketMessageConfiguration());
        builder.ApplyConfiguration(new FarmerSupportTicketStatusHistoryConfiguration());
        builder.ApplyConfiguration(new FarmerSettlementSlipArtifactConfiguration());
        builder.ApplyConfiguration(new DistributionCustomerConfiguration());
        builder.ApplyConfiguration(new TenantDistributionSettingsConfiguration());
        builder.ApplyConfiguration(new DistributionCustomerAddressConfiguration());
        builder.ApplyConfiguration(new MilkProductConfiguration());
        builder.ApplyConfiguration(new CustomerSellingRateConfiguration());
        builder.ApplyConfiguration(new SellingRateApprovalHistoryConfiguration());
        builder.ApplyConfiguration(new DistributionTaxRuleConfiguration());
        builder.ApplyConfiguration(new DistributionTaxRuleComponentConfiguration());
        builder.ApplyConfiguration(new CustomerOrderConfiguration());
        builder.ApplyConfiguration(new CustomerOrderItemConfiguration());
        builder.ApplyConfiguration(new RecurringCustomerOrderConfiguration());
        builder.ApplyConfiguration(new RecurringCustomerOrderItemConfiguration());
        builder.ApplyConfiguration(new RecurringOrderGenerationConfiguration());
        builder.ApplyConfiguration(new DeliveryRouteConfiguration());
        builder.ApplyConfiguration(new DeliveryRouteStopConfiguration());
        builder.ApplyConfiguration(new DistributionVehicleProfileConfiguration());
        builder.ApplyConfiguration(new DeliveryRouteAssignmentConfiguration());
        builder.ApplyConfiguration(new DistributionDispatchConfiguration());
        builder.ApplyConfiguration(new DistributionDispatchItemConfiguration());
        builder.ApplyConfiguration(new DistributionStockReservationConfiguration());
        builder.ApplyConfiguration(new DeliveryConfirmationConfiguration());
        builder.ApplyConfiguration(new DeliveryConfirmationItemConfiguration());
        builder.ApplyConfiguration(new DeliveryProofConfiguration());
        builder.ApplyConfiguration(new DeliveryStatusHistoryConfiguration());
        builder.ApplyConfiguration(new MilkReturnConfiguration());
        builder.ApplyConfiguration(new MilkReturnItemConfiguration());
        builder.ApplyConfiguration(new ReturnQualityInspectionConfiguration());
        builder.ApplyConfiguration(new ReturnQualityInspectionAssayConfiguration());
        builder.ApplyConfiguration(new DistributionWastageConfiguration());
        builder.ApplyConfiguration(new CustomerInvoiceConfiguration());
        builder.ApplyConfiguration(new CustomerInvoiceItemConfiguration());
        builder.ApplyConfiguration(new CustomerInvoiceItemTaxComponentConfiguration());
        builder.ApplyConfiguration(new CustomerCreditNoteConfiguration());
        builder.ApplyConfiguration(new CustomerPaymentConfiguration());
        builder.ApplyConfiguration(new CustomerPaymentAllocationConfiguration());
        builder.ApplyConfiguration(new CustomerPaymentReversalConfiguration());
        builder.ApplyConfiguration(new CustomerPaymentReversalAllocationConfiguration());
        builder.ApplyConfiguration(new CustomerReceivableLedgerConfiguration());
        builder.ApplyConfiguration(new CustomerCreditOverrideConfiguration());
        SaasBillingConfiguration.Configure(builder);
        ConfigureSaasConcurrency(builder);
        new AnimalHealthEntityConfiguration().Configure(builder);
        if (Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
        {
            // SQLite stores EF decimal values as text; cast explicitly so the financial invariant is numeric.
            builder.Entity<FarmerLedgerEntry>().ToTable("FarmerLedgerEntries", table =>
                table.HasCheckConstraint("CK_FarmerLedgerEntries_Amounts",
                    "CAST([DebitAmount] AS NUMERIC) >= 0 AND CAST([CreditAmount] AS NUMERIC) >= 0 AND ((CAST([DebitAmount] AS NUMERIC) = 0 AND CAST([CreditAmount] AS NUMERIC) > 0) OR (CAST([DebitAmount] AS NUMERIC) > 0 AND CAST([CreditAmount] AS NUMERIC) = 0) OR ([EntryType] = 'OpeningBalance' AND CAST([DebitAmount] AS NUMERIC) = 0 AND CAST([CreditAmount] AS NUMERIC) = 0))"));
            builder.Entity<ChillingCentre>().ToTable("ChillingCentres", table =>
                table.HasCheckConstraint("CK_ChillingCentres_Location",
                    "([Latitude] IS NULL AND [Longitude] IS NULL) OR (CAST([Latitude] AS NUMERIC) BETWEEN -90 AND 90 AND CAST([Longitude] AS NUMERIC) BETWEEN -180 AND 180)"));
        }
        if (!Database.IsSqlServer())
        {
            builder.Entity<MilkCollection>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<MilkCollectionCorrection>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<TenantUserPermissionGrant>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<MilkCollectionAdjustment>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<TenantMilkPricingSettings>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<MilkRateChart>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<FarmerSettlement>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<FarmerPayment>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<FarmerPaymentAdjustment>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<FarmerSettlementAddendum>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<FarmerAdvance>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<FarmerAdvanceRecoveryPlan>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<FarmerAdvanceReversalRequest>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<FarmerSettlementReversal>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<InventoryCategory>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<InventoryProduct>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<InventorySupplier>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<InventoryPurchase>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<InventoryStockBalance>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<InventorySale>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<TenantQualityConfiguration>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<MilkQualityStandard>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<MilkQualitySample>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<MilkQualityRetestRequest>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<ChillingCentre>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<ChillingCentreUserAssignment>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<MilkStorageTank>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<TenantChillingSettings>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<MilkReceipt>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<MilkTransfer>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<MilkDispatch>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<TankMaintenanceRecord>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<MilkStockAdjustment>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<Worker>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<WorkerWorksiteAssignment>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<WorkShift>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<WorkerShiftAssignment>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<TenantWorkforceSettings>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<WorkerAttendance>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<WorkerAttendanceCorrectionRequest>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<WorkerLeaveRequest>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<WorkerOvertimeRequest>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<WorkerIncentiveRule>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<WorkerIncentiveCalculation>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<WorkerCollectionIncentiveExclusion>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<WorkerIncentiveAdjustment>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<WorkerPayrollPeriod>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<WorkerPayrollAdjustment>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<WorkerPayrollPayment>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<TenantExpenseSettings>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<BeneficiaryBankAccount>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<TenantBankPaymentSettings>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<BankPaymentBatch>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<BankPaymentBatchItem>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<BankPaymentResponseImport>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<ExpenseCategory>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<ExpenseVehicle>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<DairyExpense>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<ExpenseAdjustment>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<ExpensePayment>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<ExpenseAttachment>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<ExpenseReceiptPolicy>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<RecurringExpenseSchedule>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<ExpenseBudget>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<FarmerPortalAccount>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<FarmerPortalMembership>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<FarmerPortalSession>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<FarmerPortalMobileChangeRequest>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
            builder.Entity<FarmerSupportTicket>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
        }
        if (Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
        {
            builder.Entity<BeneficiaryBankAccount>().ToTable("BeneficiaryBankAccounts", table =>
                table.HasCheckConstraint("CK_BeneficiaryBankAccounts_Last4", "length([AccountNumberLast4]) = 4"));
            // SQLite cannot order native DateTimeOffset columns; store UTC values in a sortable binary form for tests/dev.
            var dateTimeOffsetConverter = new DateTimeOffsetToBinaryConverter();
            builder.Entity<TenantExpenseSettings>().Property(x => x.UpdatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<ExpenseCategory>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<ExpenseVehicle>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<DairyExpense>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<DairyExpense>().Property(x => x.UpdatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<ExpenseApprovalHistory>().Property(x => x.PerformedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<ExpenseAdjustment>().Property(x => x.RequestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<ExpenseAdjustment>().Property(x => x.ReviewedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<ExpensePayment>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<ExpensePaymentReversal>().Property(x => x.ReversedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<ExpenseAttachment>().Property(x => x.UploadedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<ExpenseReceiptPolicy>().Property(x => x.ChangedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<RecurringExpenseSchedule>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<RecurringExpenseOccurrence>().Property(x => x.GeneratedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<ExpenseBudget>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<ExpenseBudget>().Property(x => x.ApprovedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<ExpenseBudgetRevision>().Property(x => x.ChangedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<ExpenseReportFinalization>().Property(x => x.FinalizedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BeneficiaryBankAccount>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BeneficiaryBankAccount>().Property(x => x.UpdatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BeneficiaryBankAccountHistory>().Property(x => x.ChangedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<TenantBankPaymentSettings>().Property(x => x.UpdatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankPaymentBatch>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankPaymentBatch>().Property(x => x.ApprovedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankPaymentBatch>().Property(x => x.RejectedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankPaymentBatch>().Property(x => x.ExportedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankPaymentBatch>().Property(x => x.SubmittedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankPaymentBatchItem>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankPaymentApprovalHistory>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankExportTemplate>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankExportTemplateVersion>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankExportTemplateVersion>().Property(x => x.VerifiedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankPaymentArtifact>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankPaymentArtifact>().Property(x => x.ExpiresAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankPaymentArtifact>().Property(x => x.DeletedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankSubmissionRecord>().Property(x => x.SubmittedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankPaymentResponseImport>().Property(x => x.ImportedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankPaymentResponseImport>().Property(x => x.ReviewedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankPaymentReconciliation>().Property(x => x.ReconciledAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<BankPaymentLateConfirmation>().Property(x => x.ApprovedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkCollectionCorrection>().Property(x => x.RequestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkCollectionCorrection>().Property(x => x.ReviewedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkCollection>().Property(x => x.CollectionTimeUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkCollection>().Property(x => x.ServerReceivedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkCollection>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkCollection>().Property(x => x.UpdatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkCollection>().Property(x => x.LocationScrubbedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<OperationalAuditLog>().Property(x => x.Timestamp).HasConversion(dateTimeOffsetConverter);
            builder.Entity<TenantUserPermissionGrant>().Property(x => x.GrantedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<TenantUserPermissionGrant>().Property(x => x.RevokedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkCollectionAdjustment>().Property(x => x.RequestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkCollectionAdjustment>().Property(x => x.ReviewedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkCollectionLocationScrubAudit>().Property(x => x.ScrubbedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkCollectionAdjustment>().Property(x => x.ExpectedCollectionRowVersion).HasMaxLength(8);
            builder.Entity<TenantMilkPricingSettings>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<TenantMilkPricingSettings>().Property(x => x.UpdatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkRateChart>().Property(x => x.EffectiveFromUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkRateChart>().Property(x => x.EffectiveToUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkRateChart>().Property(x => x.ApprovedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkRateChart>().Property(x => x.ActivatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkRateChart>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkRateChart>().Property(x => x.UpdatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkRateChartDetail>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkPricingHistory>().Property(x => x.PricingTimestampUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkPricingHistory>().Property(x => x.CalculatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerLedgerEntry>().Property(x => x.PostedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerSettlement>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerSettlement>().Property(x => x.UpdatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerSettlement>().Property(x => x.FinalizedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPayment>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPaymentAdjustment>().Property(x => x.RequestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPaymentAdjustment>().Property(x => x.ReviewedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerSettlementAddendum>().Property(x => x.RequestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerSettlementAddendum>().Property(x => x.ReviewedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerAdvance>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerAdvance>().Property(x => x.SubmittedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerAdvance>().Property(x => x.ApprovedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerAdvance>().Property(x => x.RejectedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerAdvance>().Property(x => x.CancelledAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerAdvanceDisbursement>().Property(x => x.ConfirmedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerAdvanceRecoveryPlan>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerAdvanceRecovery>().Property(x => x.PostedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerAdvanceReversalRequest>().Property(x => x.RequestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerAdvanceReversalRequest>().Property(x => x.ReviewedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerSettlementReversal>().Property(x => x.RequestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerSettlementReversal>().Property(x => x.ReviewedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<InventoryCategory>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<InventoryProduct>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<InventoryProduct>().Property(x => x.UpdatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<InventorySupplier>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<InventoryPurchase>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<InventoryPurchase>().Property(x => x.PostedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<InventoryBatch>().Property(x => x.ReceivedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<InventoryStockMovement>().Property(x => x.OccurredAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<InventorySale>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<InventorySale>().Property(x => x.PostedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<InventoryPurchaseReturn>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<InventorySalesReturn>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerCreditTransaction>().Property(x => x.PostedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerCreditRecovery>().Property(x => x.PostedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<TenantQualityConfiguration>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkQualityStandard>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkQualitySample>().Property(x => x.CollectedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkQualitySample>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkQualityTestAttempt>().Property(x => x.TestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkQualityTestAttempt>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkQualityDecision>().Property(x => x.DecidedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkQualityDecision>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkQualityRetestRequest>().Property(x => x.RequestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkQualityRetestRequest>().Property(x => x.ReviewedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkQualityRetestRequest>().Property(x => x.ConsumedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkQualityRetestHistory>().Property(x => x.PerformedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkAdulterationTest>().Property(x => x.TestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkAdulterationTest>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkQualityPriceSegment>().Property(x => x.PricingTimestampUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkQualityPriceSegment>().Property(x => x.CalculatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkQualityStandard>().Property(x => x.ApprovedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<ChillingCentre>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<ChillingCentre>().Property(x => x.UpdatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<ChillingCentreUserAssignment>().Property(x => x.AssignedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<ChillingCentreUserAssignment>().Property(x => x.RevokedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkStorageTank>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkStorageTank>().Property(x => x.UpdatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<TenantChillingSettings>().Property(x => x.UpdatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkReceipt>().Property(x => x.ReceivedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkReceipt>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkBatch>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkBatchMixingEvent>().Property(x => x.MixedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkStockMovement>().Property(x => x.PostedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkTransfer>().Property(x => x.RequestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkTransfer>().Property(x => x.ApprovedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkTransfer>().Property(x => x.DispatchedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkTransfer>().Property(x => x.ReceivedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkTransfer>().Property(x => x.DiscrepancyResolvedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkDispatch>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkDispatch>().Property(x => x.DispatchedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<TankTemperatureReading>().Property(x => x.MeasuredAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<TankTemperatureReading>().Property(x => x.EnteredAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<TankMaintenanceRecord>().Property(x => x.StartedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<TankMaintenanceRecord>().Property(x => x.CompletedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<TankCleaningRecord>().Property(x => x.StartedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<TankCleaningRecord>().Property(x => x.EndedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkStockAdjustment>().Property(x => x.RequestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkStockAdjustment>().Property(x => x.ApprovedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<Worker>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<Worker>().Property(x => x.UpdatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerWorksiteAssignment>().Property(x => x.AssignedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkShift>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerShiftAssignment>().Property(x => x.AssignedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerShiftOccurrence>().Property(x => x.StartsAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerShiftOccurrence>().Property(x => x.EndsAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerShiftOccurrence>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<TenantWorkforceSettings>().Property(x => x.UpdatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerAttendance>().Property(x => x.CheckInAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerAttendance>().Property(x => x.CheckOutAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerAttendance>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerAttendanceEvent>().Property(x => x.ReceivedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerAttendanceEvent>().Property(x => x.ClientReportedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerAttendanceEvent>().Property(x => x.LocationCapturedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerAttendanceLocationScrubAudit>().Property(x => x.ScrubbedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerAttendanceCorrectionRequest>().Property(x => x.RequestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerAttendanceCorrectionRequest>().Property(x => x.ReviewedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerLeaveRequest>().Property(x => x.RequestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerLeaveRequest>().Property(x => x.ReviewedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerLeaveBalanceEntry>().Property(x => x.PostedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerHoliday>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerOvertimeRequest>().Property(x => x.RequestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerOvertimeRequest>().Property(x => x.ReviewedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerIncentiveRule>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerIncentiveRule>().Property(x => x.ApprovedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerIncentiveCalculation>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerIncentiveCalculation>().Property(x => x.ApprovedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerCollectionIncentiveExclusion>().Property(x => x.RequestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerCollectionIncentiveExclusion>().Property(x => x.ReviewedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerIncentiveAdjustment>().Property(x => x.RequestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerIncentiveAdjustment>().Property(x => x.ApprovedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerCompensationRateHistory>().Property(x => x.ChangedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerPayrollPeriod>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerPayrollPeriod>().Property(x => x.ApprovedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerPayrollApproval>().Property(x => x.ApprovedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerPayrollAdjustment>().Property(x => x.RequestedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerPayrollAdjustment>().Property(x => x.ApprovedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<WorkerPayrollPayment>().Property(x => x.RecordedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalAccount>().Property(x => x.MobileVerifiedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalAccount>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalAccount>().Property(x => x.UpdatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalAccount>().Property(x => x.LastLoginAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalMembership>().Property(x => x.VerifiedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalMembership>().Property(x => x.RevokedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalMembership>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalInvitation>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalInvitation>().Property(x => x.ExpiresAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalInvitation>().Property(x => x.ConsumedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalInvitation>().Property(x => x.RevokedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalOtpChallenge>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalOtpChallenge>().Property(x => x.ExpiresAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalOtpChallenge>().Property(x => x.ConsumedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalOtpChallenge>().Property(x => x.InvalidatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalSession>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalSession>().Property(x => x.ExpiresAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalSession>().Property(x => x.LastSeenAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalSession>().Property(x => x.RevokedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalSecurityEvent>().Property(x => x.OccurredAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalMobileChangeRequest>().Property(x => x.CurrentMobileVerifiedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalMobileChangeRequest>().Property(x => x.NewMobileVerifiedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalMobileChangeRequest>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalMobileChangeRequest>().Property(x => x.AppliedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalMobileChangeApproval>().Property(x => x.ReviewedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalOutboxEvent>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalOutboxEvent>().Property(x => x.ProcessedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalNotification>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalNotification>().Property(x => x.ReadAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerPortalNotificationPreference>().Property(x => x.UpdatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerSupportTicket>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerSupportTicket>().Property(x => x.UpdatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerSupportTicket>().Property(x => x.ResolvedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerSupportTicketMessage>().Property(x => x.CreatedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerSupportTicketStatusHistory>().Property(x => x.ChangedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<FarmerSettlementSlipArtifact>().Property(x => x.GeneratedAtUtc).HasConversion(dateTimeOffsetConverter);
            builder.Entity<MilkRateChart>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<TenantMilkPricingSettings>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<TenantQualityConfiguration>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<MilkQualityStandard>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<FarmerSettlementAddendum>().Property(x => x.ExpectedCollectionRowVersion).HasMaxLength(8);
            builder.Entity<TenantChillingSettings>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<MilkReceipt>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<MilkTransfer>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<MilkDispatch>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<TankMaintenanceRecord>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<MilkStockAdjustment>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<FarmerPortalAccount>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<FarmerPortalMembership>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<FarmerPortalSession>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<FarmerPortalMobileChangeRequest>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<FarmerSupportTicket>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<TenantDistributionSettings>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<DistributionCustomer>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<DistributionCustomerAddress>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<MilkProduct>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<CustomerSellingRate>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<CustomerOrder>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<RecurringCustomerOrder>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<DeliveryRoute>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<DistributionVehicleProfile>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<DeliveryRouteAssignment>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<DistributionDispatch>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<DistributionStockReservation>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<DeliveryConfirmation>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<MilkReturn>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<DistributionWastage>().Property(x => x.RowVersion).HasMaxLength(8);
            builder.Entity<CustomerInvoice>().Property(x => x.RowVersion).HasMaxLength(8);
            // Keep SQLite development/tests deterministic for all tenant module timestamps and row versions.
            foreach (var entityType in builder.Model.GetEntityTypes().ToArray())
            {
                // Identity 10 maps passkey payloads as owned JSON. Calling Entity(Type) for an
                // owned CLR type promotes it to a regular entity and drops its ownership key.
                if (entityType.IsOwned()) continue;
            foreach (var property in entityType.GetProperties().ToArray())
            {
                if (property.ClrType == typeof(DateTimeOffset) || property.ClrType == typeof(DateTimeOffset?))
                    builder.Entity(entityType.ClrType).Property(property.Name).HasConversion(dateTimeOffsetConverter);
                if (property.Name == "RowVersion" && property.ClrType == typeof(byte[]))
                    builder.Entity(entityType.ClrType).Property(property.Name).ValueGeneratedNever().IsConcurrencyToken();
            }
            }
        }

        var tenantEntityTypes = builder.Model.GetEntityTypes().Where(x => typeof(ITenantOwnedEntity).IsAssignableFrom(x.ClrType)).ToArray();
        var applyFilter = typeof(ApplicationDbContext).GetMethod(nameof(ApplyTenantFilter), BindingFlags.Instance | BindingFlags.NonPublic)!;
        foreach (var entityType in tenantEntityTypes)
            applyFilter.MakeGenericMethod(entityType.ClrType).Invoke(this, [builder]);
    }

    private static void ConfigureSecurityComplianceModel(ModelBuilder builder)
    {
        builder.Entity<PermissionDefinition>(e =>
        {
            e.HasKey(x => x.Code);
            e.Property(x => x.Code).HasMaxLength(120);
            e.Property(x => x.ModuleCode).HasMaxLength(60).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(160).IsRequired();
            e.Property(x => x.Description).HasMaxLength(600);
            e.HasIndex(x => new { x.ModuleCode, x.IsEnabled });
        });
        builder.Entity<TenantRole>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(50);
            e.Property(x => x.DisplayName).HasMaxLength(100);
            e.Property(x => x.IdentityRoleName).HasMaxLength(100);
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.CreatedByUserId).HasMaxLength(450);
            e.Property(x => x.RowVersion).HasMaxLength(8).ValueGeneratedNever().IsConcurrencyToken();
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            e.HasIndex(x => x.IdentityRoleName).IsUnique();
        });
        builder.Entity<TenantRolePermission>(e =>
        {
            e.HasKey(x => new { x.TenantId, x.RoleName, x.PermissionCode });
            e.Property(x => x.RoleName).HasMaxLength(100);
            e.Property(x => x.PermissionCode).HasMaxLength(120);
            e.Property(x => x.UpdatedByUserId).HasMaxLength(450);
            e.Property(x => x.RowVersion).HasMaxLength(8).ValueGeneratedNever().IsConcurrencyToken();
            e.HasOne<PermissionDefinition>().WithMany().HasForeignKey(x => x.PermissionCode).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.TenantId, x.RoleName, x.IsGranted });
        });
        builder.Entity<TenantUserPermissionOverride>(e =>
        {
            e.Property(x => x.UserId).HasMaxLength(450);
            e.Property(x => x.PermissionCode).HasMaxLength(120);
            e.Property(x => x.ScopeType).HasMaxLength(30);
            e.Property(x => x.ApprovedByUserId).HasMaxLength(450);
            e.Property(x => x.RowVersion).HasMaxLength(8).ValueGeneratedNever().IsConcurrencyToken();
            e.HasOne<PermissionDefinition>().WithMany().HasForeignKey(x => x.PermissionCode).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.TenantId, x.UserId, x.PermissionCode, x.IsActive });
            e.HasIndex(x => new { x.TenantId, x.ScopeType, x.ScopeId });
        });
        builder.Entity<PermissionChangeRequest>(e =>
        {
            e.Property(x => x.ChangeType).HasMaxLength(40);
            e.Property(x => x.RoleName).HasMaxLength(100);
            e.Property(x => x.TargetUserId).HasMaxLength(450);
            e.Property(x => x.PermissionCode).HasMaxLength(120);
            e.Property(x => x.ScopeType).HasMaxLength(30);
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.Property(x => x.RequestedByUserId).HasMaxLength(450);
            e.Property(x => x.ReviewedByUserId).HasMaxLength(450);
            e.Property(x => x.ReviewReason).HasMaxLength(1000);
            e.Property(x => x.RowVersion).HasMaxLength(8).ValueGeneratedNever().IsConcurrencyToken();
            e.HasOne<PermissionDefinition>().WithMany().HasForeignKey(x => x.PermissionCode).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.TenantId, x.State, x.RequestedAtUtc });
        });
        builder.Entity<PermissionChangeHistory>(e =>
        {
            e.Property(x => x.Action).HasMaxLength(40);
            e.Property(x => x.ActorUserId).HasMaxLength(450);
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.HasIndex(x => new { x.TenantId, x.RequestId, x.OccurredAtUtc });
            e.ToTable("PermissionChangeHistories", t => t.HasTrigger("TR_PermissionChangeHistories_Immutable"));
        });
        builder.Entity<RoleAssignmentHistory>(e =>
        {
            e.Property(x => x.UserId).HasMaxLength(450);
            e.Property(x => x.RoleName).HasMaxLength(100);
            e.Property(x => x.Action).HasMaxLength(40);
            e.Property(x => x.ActorUserId).HasMaxLength(450);
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.HasIndex(x => new { x.TenantId, x.UserId, x.OccurredAtUtc });
            e.ToTable("RoleAssignmentHistories", t => t.HasTrigger("TR_RoleAssignmentHistories_Immutable"));
        });
        builder.Entity<AuditEvent>(e =>
        {
            e.Property(x => x.ActorUserId).HasMaxLength(450);
            e.Property(x => x.ActorType).HasMaxLength(30);
            e.Property(x => x.ModuleCode).HasMaxLength(60);
            e.Property(x => x.EntityType).HasMaxLength(100);
            e.Property(x => x.EntityId).HasMaxLength(100);
            e.Property(x => x.Action).HasMaxLength(100);
            e.Property(x => x.Outcome).HasMaxLength(40);
            e.Property(x => x.CorrelationId).HasMaxLength(100);
            e.Property(x => x.RequestId).HasMaxLength(100);
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.Property(x => x.SourceIpHash).HasMaxLength(128);
            e.Property(x => x.UserAgent).HasMaxLength(512);
            e.HasIndex(x => new { x.TenantId, x.OccurredAtUtc, x.Id });
            e.HasIndex(x => new { x.ModuleCode, x.Action, x.OccurredAtUtc });
            e.HasIndex(x => x.CorrelationId);
            e.ToTable("AuditEvents", t => t.HasTrigger("TR_AuditEvents_Immutable"));
        });
        builder.Entity<AuditEventDetail>(e =>
        {
            e.Property(x => x.FieldName).HasMaxLength(100);
            e.Property(x => x.BeforeValue).HasMaxLength(2000);
            e.Property(x => x.AfterValue).HasMaxLength(2000);
            e.HasOne<AuditEvent>().WithMany().HasForeignKey(x => x.AuditEventId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.AuditEventId);
            e.ToTable("AuditEventDetails", t => t.HasTrigger("TR_AuditEventDetails_Immutable"));
        });
        builder.Entity<AuditIntegrityRecord>(e =>
        {
            e.Property(x => x.PreviousHash).HasMaxLength(128);
            e.Property(x => x.EventHash).HasMaxLength(128);
            e.Property(x => x.KeyId).HasMaxLength(100);
            e.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
            e.HasIndex(x => x.AuditEventId).IsUnique();
            e.ToTable("AuditIntegrityRecords", t => t.HasTrigger("TR_AuditIntegrityRecords_Immutable"));
        });
        builder.Entity<AuditOutbox>(e =>
        {
            e.Property(x => x.LastErrorCode).HasMaxLength(80);
            e.HasIndex(x => new { x.DeliveredAtUtc, x.CreatedAtUtc });
            e.HasIndex(x => x.AuditEventId).IsUnique();
        });
        builder.Entity<AuditExportRecord>(e =>
        {
            e.Property(x => x.ActorUserId).HasMaxLength(450);
            e.Property(x => x.ExportType).HasMaxLength(100);
            e.Property(x => x.FilterSnapshotJson).HasMaxLength(4000);
            e.Property(x => x.FileSha256).HasMaxLength(64);
            e.Property(x => x.StorageKey).HasMaxLength(500);
            e.Property(x => x.Outcome).HasMaxLength(40);
            e.HasIndex(x => new { x.TenantId, x.OccurredAtUtc });
        });
        builder.Entity<ApprovalPolicy>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(80);
            e.Property(x => x.ModuleCode).HasMaxLength(60);
            e.Property(x => x.ActionCode).HasMaxLength(100);
            e.Property(x => x.UpdatedByUserId).HasMaxLength(450);
            e.Property(x => x.RowVersion).HasMaxLength(8).ValueGeneratedNever().IsConcurrencyToken();
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.ModuleCode, x.ActionCode, x.IsEnabled });
        });
        builder.Entity<ApprovalPolicyVersion>(e =>
        {
            e.Property(x => x.StepsJson).HasMaxLength(4000);
            e.Property(x => x.CreatedByUserId).HasMaxLength(450);
            e.HasIndex(x => new { x.TenantId, x.PolicyId, x.Version }).IsUnique();
        });
        builder.Entity<ApprovalRequest>(e =>
        {
            e.Property(x => x.ModuleCode).HasMaxLength(60);
            e.Property(x => x.ActionCode).HasMaxLength(100);
            e.Property(x => x.SourceEntityType).HasMaxLength(100);
            e.Property(x => x.SourceEntityId).HasMaxLength(100);
            e.Property(x => x.ExpectedRowVersion).HasMaxLength(100);
            e.Property(x => x.SourceSnapshotJson).HasMaxLength(8000);
            e.Property(x => x.RequestedByUserId).HasMaxLength(450);
            e.Property(x => x.IdempotencyKey).HasMaxLength(100);
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.Property(x => x.RowVersion).HasMaxLength(8).ValueGeneratedNever().IsConcurrencyToken();
            e.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.State, x.RequestedAtUtc });
        });
        builder.Entity<ApprovalStep>(e =>
        {
            e.Property(x => x.RequiredRoleName).HasMaxLength(100);
            e.Property(x => x.RequiredPermissionCode).HasMaxLength(120);
            e.HasIndex(x => new { x.TenantId, x.ApprovalRequestId, x.StepNumber }).IsUnique();
        });
        builder.Entity<ApprovalDecision>(e =>
        {
            e.Property(x => x.ActorUserId).HasMaxLength(450);
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.HasIndex(x => new { x.TenantId, x.ApprovalStepId, x.ActorUserId }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.ApprovalRequestId, x.DecidedAtUtc });
            e.ToTable("ApprovalDecisions", t => t.HasTrigger("TR_ApprovalDecisions_Immutable"));
        });
        builder.Entity<ApprovalHistory>(e =>
        {
            e.Property(x => x.Action).HasMaxLength(40);
            e.Property(x => x.ActorUserId).HasMaxLength(450);
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.HasIndex(x => new { x.TenantId, x.ApprovalRequestId, x.OccurredAtUtc });
            e.ToTable("ApprovalHistories", t => t.HasTrigger("TR_ApprovalHistories_Immutable"));
        });
        builder.Entity<SecurityEvent>(e =>
        {
            e.Property(x => x.ActorUserId).HasMaxLength(450);
            e.Property(x => x.EventCode).HasMaxLength(100);
            e.Property(x => x.Outcome).HasMaxLength(40);
            e.Property(x => x.SubjectHash).HasMaxLength(128);
            e.Property(x => x.CorrelationId).HasMaxLength(100);
            e.HasIndex(x => new { x.TenantId, x.OccurredAtUtc });
            e.HasIndex(x => new { x.EventCode, x.Outcome, x.OccurredAtUtc });
            e.ToTable("SecurityEvents", t => t.HasTrigger("TR_SecurityEvents_Immutable"));
        });
        builder.Entity<SecurityPolicy>(e =>
        {
            e.Property(x => x.RuleCode).HasMaxLength(100);
            e.Property(x => x.UpdatedByUserId).HasMaxLength(450);
            e.HasIndex(x => new { x.TenantId, x.RuleCode }).IsUnique();
        });
        builder.Entity<PlatformSupportAccessRequest>(e =>
        {
            e.Property(x => x.RequestedByUserId).HasMaxLength(450);
            e.Property(x => x.RequestReason).HasMaxLength(1000);
            e.Property(x => x.DecidedByUserId).HasMaxLength(450);
            e.Property(x => x.DecisionReason).HasMaxLength(1000);
            e.Property(x => x.RowVersion).HasMaxLength(8).ValueGeneratedNever().IsConcurrencyToken();
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.TenantId, x.State, x.RequestedAtUtc });
            e.HasIndex(x => new { x.RequestedByUserId, x.State, x.ExpiresAtUtc });
        });
        builder.Entity<SecurityAlert>(e =>
        {
            e.Property(x => x.RuleCode).HasMaxLength(100);
            e.Property(x => x.DeduplicationKey).HasMaxLength(150);
            e.Property(x => x.Summary).HasMaxLength(500);
            e.HasIndex(x => new { x.TenantId, x.State, x.LastSeenAtUtc });
            e.HasIndex(x => new { x.TenantId, x.RuleCode, x.DeduplicationKey });
        });
        builder.Entity<SecurityAlertReview>(e =>
        {
            e.Property(x => x.ActorUserId).HasMaxLength(450);
            e.Property(x => x.Action).HasMaxLength(40);
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.HasIndex(x => new { x.AlertId, x.OccurredAtUtc });
            e.ToTable("SecurityAlertReviews", t => t.HasTrigger("TR_SecurityAlertReviews_Immutable"));
        });
        builder.Entity<SecurityNotificationPreference>(e =>
        {
            e.HasKey(x => new { x.TenantId, x.UserId });
            e.Property(x => x.UserId).HasMaxLength(450);
        });
        builder.Entity<DataRetentionPolicy>(e =>
        {
            e.Property(x => x.RecordCategory).HasMaxLength(100);
            e.Property(x => x.ArchiveDestinationCode).HasMaxLength(100);
            e.Property(x => x.UpdatedByUserId).HasMaxLength(450);
            e.HasIndex(x => new { x.TenantId, x.RecordCategory }).IsUnique();
        });
        builder.Entity<LegalHoldRecord>(e =>
        {
            e.Property(x => x.RecordCategory).HasMaxLength(100);
            e.Property(x => x.EntityType).HasMaxLength(100);
            e.Property(x => x.EntityId).HasMaxLength(100);
            e.Property(x => x.HoldReference).HasMaxLength(100);
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.Property(x => x.PlacedByUserId).HasMaxLength(450);
            e.Property(x => x.ReleasedByUserId).HasMaxLength(450);
            e.Property(x => x.ReleaseReason).HasMaxLength(1000);
            e.HasIndex(x => new { x.TenantId, x.RecordCategory, x.ReleasedAtUtc });
        });
        builder.Entity<RetentionExecutionHistory>(e =>
        {
            e.Property(x => x.RecordCategory).HasMaxLength(100);
            e.Property(x => x.TenantId).HasMaxLength(36);
            e.Property(x => x.Outcome).HasMaxLength(40);
            e.Property(x => x.ErrorCode).HasMaxLength(100);
            e.HasIndex(x => new { x.RecordCategory, x.StartedAtUtc });
            e.ToTable("RetentionExecutionHistories", t => t.HasTrigger("TR_RetentionExecutionHistories_Immutable"));
        });
        builder.Entity<ComplianceControl>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(80);
            e.Property(x => x.Domain).HasMaxLength(100);
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.AssessmentType).HasMaxLength(40);
            e.HasIndex(x => x.Code).IsUnique();
        });
        builder.Entity<TenantComplianceControl>(e =>
        {
            e.Property(x => x.OwnerUserId).HasMaxLength(450);
            e.Property(x => x.RowVersion).HasMaxLength(8).ValueGeneratedNever().IsConcurrencyToken();
            e.HasIndex(x => new { x.TenantId, x.ControlId }).IsUnique();
        });
        builder.Entity<ComplianceEvidence>(e =>
        {
            e.Property(x => x.StorageKey).HasMaxLength(500);
            e.Property(x => x.FileName).HasMaxLength(255);
            e.Property(x => x.Sha256).HasMaxLength(64);
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.UploadedByUserId).HasMaxLength(450);
            e.HasIndex(x => new { x.TenantId, x.ControlId, x.UploadedAtUtc });
            e.ToTable("ComplianceEvidence", t => t.HasTrigger("TR_ComplianceEvidence_Immutable"));
        });
        builder.Entity<ComplianceReview>(e =>
        {
            e.Property(x => x.ReviewerUserId).HasMaxLength(450);
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.HasIndex(x => new { x.TenantId, x.ControlId, x.ReviewedAtUtc });
            e.ToTable("ComplianceReviews", t => t.HasTrigger("TR_ComplianceReviews_Immutable"));
        });
        builder.Entity<ComplianceFinding>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.Severity).HasMaxLength(30);
            e.Property(x => x.State).HasMaxLength(30);
            e.Property(x => x.CreatedByUserId).HasMaxLength(450);
            e.Property(x => x.RowVersion).HasMaxLength(8).ValueGeneratedNever().IsConcurrencyToken();
            e.HasIndex(x => new { x.TenantId, x.State, x.CreatedAtUtc });
        });
        builder.Entity<ComplianceRemediation>(e =>
        {
            e.Property(x => x.ActionDescription).HasMaxLength(2000);
            e.Property(x => x.AssignedToUserId).HasMaxLength(450);
            e.Property(x => x.State).HasMaxLength(30);
            e.Property(x => x.UpdatedByUserId).HasMaxLength(450);
            e.HasIndex(x => new { x.TenantId, x.FindingId, x.State });
        });
        builder.Entity<BackupJobRecord>(e =>
        {
            e.Property(x => x.ProviderCode).HasMaxLength(80);
            e.Property(x => x.ExternalJobId).HasMaxLength(200);
            e.Property(x => x.ErrorCode).HasMaxLength(100);
            e.HasIndex(x => new { x.ProviderCode, x.ExternalJobId }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.Outcome, x.CompletedAtUtc });
            e.ToTable("BackupJobRecords", t => t.HasTrigger("TR_BackupJobRecords_Immutable"));
        });
        builder.Entity<BackupVerification>(e =>
        {
            e.Property(x => x.VerificationType).HasMaxLength(80);
            e.Property(x => x.ContentHash).HasMaxLength(128);
            e.Property(x => x.VerifiedBy).HasMaxLength(450);
            e.Property(x => x.EvidenceReference).HasMaxLength(500);
            e.HasIndex(x => new { x.BackupJobRecordId, x.VerifiedAtUtc });
            e.ToTable("BackupVerifications", t => t.HasTrigger("TR_BackupVerifications_Immutable"));
        });
        builder.Entity<RestoreTestRecord>(e =>
        {
            e.Property(x => x.RecoveryPointUtc).HasMaxLength(100);
            e.Property(x => x.EvidenceReference).HasMaxLength(500);
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.Property(x => x.RecordedByUserId).HasMaxLength(450);
            e.HasIndex(x => new { x.TenantId, x.Outcome, x.StartedAtUtc });
            e.ToTable("RestoreTestRecords", t => t.HasTrigger("TR_RestoreTestRecords_Immutable"));
        });
        builder.Entity<RecoveryIncident>(e =>
        {
            e.Property(x => x.IncidentReference).HasMaxLength(100);
            e.Property(x => x.State).HasMaxLength(30);
            e.Property(x => x.RecoveryPointObjective).HasMaxLength(100);
            e.Property(x => x.RecoveryTimeObjective).HasMaxLength(100);
            e.Property(x => x.Summary).HasMaxLength(2000);
            e.Property(x => x.OpenedByUserId).HasMaxLength(450);
            e.HasIndex(x => new { x.TenantId, x.IncidentReference }).IsUnique();
        });

        // Tenant-owned security/compliance rows carry their own tenant key and use explicit
        // tenant validation on writes in ApplicationDbContext in addition to query filters.
        var tenantOwnedSecurityEntities = new[]
        {
            typeof(TenantRole), typeof(TenantRolePermission), typeof(TenantUserPermissionOverride), typeof(PermissionChangeRequest),
            typeof(PermissionChangeHistory), typeof(RoleAssignmentHistory), typeof(AuditExportRecord),
            typeof(ApprovalPolicy), typeof(ApprovalPolicyVersion), typeof(ApprovalRequest), typeof(ApprovalStep),
            typeof(ApprovalDecision), typeof(ApprovalHistory), typeof(SecurityNotificationPreference),
            typeof(TenantComplianceControl), typeof(ComplianceEvidence), typeof(ComplianceReview),
            typeof(ComplianceFinding), typeof(ComplianceRemediation)
        };
        foreach (var clrType in tenantOwnedSecurityEntities)
        {
            if (builder.Model.FindEntityType(clrType)?.FindProperty(nameof(ITenantOwnedEntity.TenantId)) is not null)
                builder.Entity(clrType).HasOne(typeof(Tenant), null)
                    .WithMany().HasForeignKey(nameof(ITenantOwnedEntity.TenantId)).OnDelete(DeleteBehavior.Restrict);
        }
    }

    private void ApplyTenantFilter<TEntity>(ModelBuilder builder) where TEntity : class, ITenantOwnedEntity
    {
        builder.Entity<TEntity>().HasQueryFilter(entity => CurrentTenantId.HasValue && entity.TenantId == CurrentTenantId.Value);
    }

    private void PrepareApplicationUserTenantKeys()
    {
        foreach (var entry in ChangeTracker.Entries<ApplicationUser>()
                     .Where(x => x.State is EntityState.Added or EntityState.Modified))
            entry.Entity.TenantMembershipKey = entry.Entity.TenantId ?? Guid.Empty;
    }

    private void PrepareSaasRowVersions()
    {
        var concurrencyEntities = new HashSet<string>(StringComparer.Ordinal)
        {
            nameof(Tenant), nameof(TenantProvisioningRequest), nameof(TenantTrial), nameof(TenantSubscription),
            nameof(TenantUsageCounter), nameof(SubscriptionPlan), nameof(SubscriptionPlanVersion),
            nameof(SubscriptionInvoice), nameof(SubscriptionPayment), nameof(SubscriptionCoupon), nameof(SubscriptionAdjustment), nameof(SaasPlatformSettings)
        };
        foreach (var entry in ChangeTracker.Entries().Where(entry => concurrencyEntities.Contains(entry.Metadata.ClrType.Name)
            && entry.State is EntityState.Added or EntityState.Modified))
        {
            if (entry.Metadata.FindProperty("RowVersion") is not null)
                entry.Property("RowVersion").CurrentValue = RandomNumberGenerator.GetBytes(8);
        }
    }

    private static void ConfigureSaasConcurrency(ModelBuilder builder)
    {
        builder.Entity<Tenant>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
        builder.Entity<TenantProvisioningRequest>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
        builder.Entity<TenantTrial>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
        builder.Entity<TenantSubscription>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
        builder.Entity<TenantUsageCounter>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
        builder.Entity<TenantStorageUsageArtifact>().HasKey(x => new { x.TenantId, x.ProviderCode, x.StorageKey });
        builder.Entity<TenantStorageUsageArtifact>().Property(x => x.ProviderCode).HasMaxLength(32).IsRequired();
        builder.Entity<TenantStorageUsageArtifact>().Property(x => x.StorageKey).HasMaxLength(512).IsRequired();
        builder.Entity<TenantStorageUsageArtifact>().HasIndex(x => new { x.TenantId, x.ProviderCode });
        builder.Entity<TenantStorageUsageArtifact>().HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<TenantStorageUsageBaseline>().HasKey(x => new { x.TenantId, x.ProviderCode });
        builder.Entity<TenantStorageUsageBaseline>().Property(x => x.ProviderCode).HasMaxLength(32).IsRequired();
        builder.Entity<TenantStorageUsageBaseline>().HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<SubscriptionPlan>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
        builder.Entity<SubscriptionPlanVersion>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
        builder.Entity<SubscriptionInvoice>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
        builder.Entity<SubscriptionPayment>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
        builder.Entity<SubscriptionCoupon>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
        builder.Entity<SubscriptionAdjustment>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
        builder.Entity<SaasPlatformSettings>().Property(x => x.RowVersion).ValueGeneratedNever().IsConcurrencyToken();
    }

    private Dictionary<(Guid TenantId, string LimitCode), int> GetSaasLimitChanges()
    {
        var changes = new Dictionary<(Guid, string), int>();
        AddChanges(ChangeTracker.Entries<Farmer>(), "FARMERS", x => x.Entity.TenantId);
        AddChanges(ChangeTracker.Entries<Collector>(), "COLLECTORS", x => x.Entity.TenantId);
        AddChanges(ChangeTracker.Entries<ChillingCentre>(), "CHILLING_CENTRES", x => x.Entity.TenantId);
        AddChanges(ChangeTracker.Entries<ApplicationUser>().Where(x => x.Entity.TenantId.HasValue), "USERS", x => x.Entity.TenantId!.Value);
        return changes;

        void AddChanges<TEntity>(IEnumerable<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<TEntity>> entries,
            string code, Func<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<TEntity>, Guid> getTenant) where TEntity : class
        {
            foreach (var entry in entries)
            {
                var tenantId = getTenant(entry);
                var activeProperty = entry.Metadata.FindProperty("IsActive");
                var delta = 0;
                if (entry.State == EntityState.Added)
                    delta = activeProperty is null || Equals(entry.Property("IsActive").CurrentValue, true) ? 1 : 0;
                else if (entry.State == EntityState.Modified && activeProperty is not null)
                {
                    var wasActive = Equals(entry.Property("IsActive").OriginalValue, true);
                    var isActive = Equals(entry.Property("IsActive").CurrentValue, true);
                    delta = isActive == wasActive ? 0 : isActive ? 1 : -1;
                }
                if (entry.State == EntityState.Deleted) delta = -1;
                if (delta != 0)
                {
                    var key = (tenantId, code);
                    changes[key] = changes.GetValueOrDefault(key) + delta;
                }
            }
        }
    }

    private async Task EnforceSaasLimitsAsync(Dictionary<(Guid TenantId, string LimitCode), int> changes, CancellationToken ct)
    {
        if (changes.Count == 0) return;
        foreach (var ((tenantId, limitCode), delta) in changes)
        {
            var enforced = await Tenants.IgnoreQueryFilters().AsNoTracking().Where(x => x.Id == tenantId)
                .Select(x => x.SubscriptionEnforcementEnabled).SingleOrDefaultAsync(ct);
            if (!enforced) continue;
            var now = DateTimeOffset.UtcNow;
            // Snapshot intervals include temporary overrides and their scheduled restore. Resolve
            // UTC boundaries in memory so SQL Server and SQLite use identical semantics.
            var snapshotRows = await TenantEntitlementSnapshots.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.TenantId == tenantId).ToListAsync(ct);
            foreach (var tracked in ChangeTracker.Entries<TenantEntitlementSnapshot>()
                         .Where(x => x.Entity.TenantId == tenantId && x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                snapshotRows.RemoveAll(x => x.Id == tracked.Entity.Id);
                if (tracked.State is EntityState.Added or EntityState.Modified) snapshotRows.Add(tracked.Entity);
            }
            var snapshot = snapshotRows.Where(x => x.EffectiveFromUtc <= now
                    && (x.EffectiveToUtc is null || x.EffectiveToUtc > now))
                .OrderByDescending(x => x.EffectiveFromUtc).FirstOrDefault();
            var limitJson = snapshot?.LimitSnapshotJson;
            if (limitJson is null)
                throw new InvalidOperationException("This dairy has no active plan entitlement snapshot. Contact the platform administrator before adding users or master records.");
            var limits = JsonSerializer.Deserialize<Dictionary<string, long>>(limitJson)
                ?? throw new InvalidOperationException("The active plan limit snapshot is invalid.");
            if (!limits.TryGetValue(limitCode, out var limit))
                throw new InvalidOperationException($"The active plan is missing the required {limitCode} limit. Contact the platform administrator.");
            var current = await CountSaasLimitAsync(tenantId, limitCode, ct);
            var next = Math.Max(0, current + delta);
            if (next > limit) throw new InvalidOperationException($"The dairy has reached its plan limit of {limit} for {limitCode.ToLowerInvariant().Replace('_', ' ')}.");
            var counter = await TenantUsageCounters.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.LimitCode == limitCode, ct);
            if (counter is null)
                TenantUsageCounters.Add(new TenantUsageCounter { TenantId = tenantId, LimitCode = limitCode, CurrentValue = next, LimitValue = limit, UpdatedAtUtc = DateTimeOffset.UtcNow });
            else
            {
                counter.CurrentValue = next;
                counter.LimitValue = limit;
                counter.UpdatedAtUtc = DateTimeOffset.UtcNow;
            }
        }
    }

    private Task<long> CountSaasLimitAsync(Guid tenantId, string limitCode, CancellationToken ct) => limitCode switch
    {
        "FARMERS" => Farmers.IgnoreQueryFilters().LongCountAsync(x => x.TenantId == tenantId && x.IsActive, ct),
        "COLLECTORS" => Collectors.IgnoreQueryFilters().LongCountAsync(x => x.TenantId == tenantId && x.IsActive, ct),
        "CHILLING_CENTRES" => ChillingCentres.IgnoreQueryFilters().LongCountAsync(x => x.TenantId == tenantId && x.IsActive, ct),
        "USERS" => Users.IgnoreQueryFilters().LongCountAsync(x => x.TenantId == tenantId && x.IsActive, ct),
        _ => Task.FromResult(0L)
    };

    private async Task AcquireSaasLimitLocksAsync(IEnumerable<(Guid TenantId, string LimitCode)> keys, CancellationToken ct)
    {
        if (!string.Equals(Database.ProviderName, "Microsoft.EntityFrameworkCore.SqlServer", StringComparison.Ordinal)) return;
        foreach (var key in keys.OrderBy(x => x.TenantId).ThenBy(x => x.LimitCode, StringComparer.Ordinal))
        {
            var resource = $"DairyManagement:SaasLimit:{key.TenantId:N}:{key.LimitCode}";
            await Database.ExecuteSqlInterpolatedAsync($"DECLARE @result int; EXEC @result = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000; IF @result < 0 THROW 50001, 'Unable to acquire SaaS limit lock', 1;", ct);
        }
    }

    private async Task AcquireAuditChainLocksAsync(IEnumerable<Guid?> tenantIds, CancellationToken ct)
    {
        if (!string.Equals(Database.ProviderName, "Microsoft.EntityFrameworkCore.SqlServer", StringComparison.Ordinal)) return;
        foreach (var tenantId in tenantIds.Distinct().OrderBy(x => x?.ToString("N") ?? "platform", StringComparer.Ordinal))
        {
            var resource = $"DairyManagement:AuditChain:{tenantId?.ToString("N") ?? "platform"}";
            await Database.ExecuteSqlInterpolatedAsync($"DECLARE @result int; EXEC @result = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000; IF @result < 0 THROW 50002, 'Unable to acquire audit chain lock', 1;", ct);
        }
    }

    private async Task PrepareAuditIntegrityRecordsAsync(CancellationToken ct)
    {
        ChangeTracker.DetectChanges();
        var existing = ChangeTracker.Entries<AuditIntegrityRecord>().Select(x => x.Entity.AuditEventId).ToHashSet();
        var events = ChangeTracker.Entries<AuditEvent>().Where(x => x.State == EntityState.Added)
            .Select(x => x.Entity).Where(x => !existing.Contains(x.Id)).OrderBy(x => x.TenantId).ThenBy(x => x.OccurredAtUtc).ThenBy(x => x.Id).ToArray();
        foreach (var group in events.GroupBy(x => x.TenantId))
        {
            var previousHash = await AuditIntegrityRecords.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.TenantId == group.Key).OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
                .Select(x => x.EventHash).FirstOrDefaultAsync(ct);
            foreach (var auditEvent in group)
            {
                var hash = AuditIntegrityHasher.Compute(auditEvent, previousHash);
                AuditIntegrityRecords.Add(new AuditIntegrityRecord
                {
                    TenantId = group.Key, AuditEventId = auditEvent.Id, PreviousHash = previousHash,
                    EventHash = hash, KeyId = AuditIntegrityHasher.KeyId, CreatedAtUtc = DateTimeOffset.UtcNow
                });
                previousHash = hash;
            }
        }
    }

    private void EnqueueCentralAuditEvents()
    {
        ChangeTracker.DetectChanges();
        var existing = ChangeTracker.Entries<AuditEvent>().Where(x => x.State == EntityState.Added)
            .Select(x => (x.Entity.TenantId, x.Entity.ActorUserId, x.Entity.EntityType, x.Entity.EntityId, x.Entity.Action))
            .ToHashSet();
        foreach (var entry in ChangeTracker.Entries<OperationalAuditLog>().Where(x => x.State == EntityState.Added).ToArray())
        {
            var source = entry.Entity;
            var key = ((Guid?)source.TenantId, (string?)source.PerformedBy, source.EntityType, (string?)source.EntityId.ToString("N"), source.ActionName);
            if (!existing.Add(key)) continue;
            AddCentralAuditEvent(source.TenantId, source.PerformedBy, source.EntityType, source.EntityId.ToString("N"), source.ActionName);
        }
        foreach (var entry in ChangeTracker.Entries<SaasAuditLog>().Where(x => x.State == EntityState.Added).ToArray())
        {
            var source = entry.Entity;
            var key = (source.TenantId, (string?)source.ActorUserId, source.EntityType, source.EntityId, source.Action);
            if (!existing.Add(key)) continue;
            AddCentralAuditEvent(source.TenantId, source.ActorUserId, source.EntityType, source.EntityId, source.Action,
                moduleCode: "Subscriptions");
        }
    }

    private void AddCentralAuditEvent(Guid? tenantId, string? actorId, string entityType, string? entityId,
        string action, string moduleCode = "Operations")
    {
        var auditEvent = new AuditEvent
        {
            TenantId = tenantId, ActorUserId = actorId, ActorType = actorId is null ? "System" : "User",
            ModuleCode = moduleCode, EntityType = entityType, EntityId = entityId, Action = action,
            Outcome = "Succeeded", CorrelationId = System.Diagnostics.Activity.Current?.TraceId.ToString(),
            RequestId = System.Diagnostics.Activity.Current?.Id
        };
        AuditEvents.Add(auditEvent);
        AuditOutbox.Add(new AuditOutbox { AuditEventId = auditEvent.Id });
    }

    private async Task ValidateRestrictedTenantWritesAsync(CancellationToken ct)
    {
        var financialTypes = new HashSet<Type>
        {
            typeof(TenantTrial), typeof(TrialEligibilityRecord), typeof(TrialExtensionHistory), typeof(TenantSubscription),
            typeof(SubscriptionBillingCycle), typeof(TenantEntitlementSnapshot), typeof(TenantUsageCounter),
            typeof(SubscriptionInvoice), typeof(SubscriptionInvoiceLine), typeof(SubscriptionInvoiceTaxComponent),
            typeof(SubscriptionPayment), typeof(SubscriptionRefund), typeof(SubscriptionCreditNote), typeof(SubscriptionAdjustment),
            typeof(SubscriptionCouponRedemption)
        };
        var changed = ChangeTracker.Entries<ITenantOwnedEntity>().Where(entry =>
            (entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            && !financialTypes.Contains(entry.Metadata.ClrType)).ToArray();
        foreach (var tenantId in changed.Select(x => x.Entity.TenantId).Distinct())
        {
            var tenant = await Tenants.IgnoreQueryFilters().AsNoTracking().Where(x => x.Id == tenantId)
                .Select(x => new { x.IsActive, x.SubscriptionEnforcementEnabled }).SingleOrDefaultAsync(ct);
            if (tenant is null || !tenant.IsActive || !tenant.SubscriptionEnforcementEnabled) continue;
            var subscription = await TenantSubscriptions.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == tenantId)
                .OrderByDescending(x => x.StartedAtUtc).Select(x => new
                { x.State, x.CurrentPeriodEndAtUtc, x.GraceEndsAtUtc, x.CancelledAtUtc }).FirstOrDefaultAsync(ct);
            var now = DateTimeOffset.UtcNow;
            var restricted = subscription is null
                || subscription.State is SubscriptionState.Expired or SubscriptionState.Suspended
                || (subscription.State == SubscriptionState.Trialing && (subscription.CurrentPeriodEndAtUtc is null || subscription.CurrentPeriodEndAtUtc <= now))
                || ((subscription.State is SubscriptionState.PastDue or SubscriptionState.GracePeriod)
                    && (subscription.GraceEndsAtUtc is null || subscription.GraceEndsAtUtc <= now))
                || (subscription.State == SubscriptionState.Cancelled && (subscription.CancelledAtUtc is null || subscription.CancelledAtUtc <= now));
            if (restricted) throw new InvalidOperationException("This dairy workspace is read-only until its subscription is renewed. Tenant business records were not changed.");
        }
    }

    private void ValidateTenantWrites()
    {
        foreach (var entry in ChangeTracker.Entries<ITenantOwnedEntity>().Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (_tenantContext?.IsPlatformAdmin == true) continue;
            var currentTenant = _tenantContext?.TenantId;
            var authorizedScopeTenant = _farmerPortalWriteScope?.TenantId;
            var saasScopeTenant = _saasTenantWriteScope?.TenantId;
            if (_saasTenantWriteScope?.IsPlatformOperation == true) continue;
            if ((!currentTenant.HasValue || entry.Entity.TenantId != currentTenant.Value)
                && (!authorizedScopeTenant.HasValue || entry.Entity.TenantId != authorizedScopeTenant.Value)
                && (!saasScopeTenant.HasValue || entry.Entity.TenantId != saasScopeTenant.Value))
                throw new UnauthorizedAccessException("A dairy user cannot write data outside the authenticated tenant.");
        }
    }

    private void ValidateImmutableMilkLedger()
    {
        if (ChangeTracker.Entries<MilkStockMovement>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Milk stock movements are immutable. Correct stock with an authorized compensating movement.");
        if (ChangeTracker.Entries<CustomerReceivableLedger>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Customer receivable ledger entries are immutable. Reverse or adjust with a new posting.");
        if (ChangeTracker.Entries<CustomerPaymentAllocation>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Customer payment allocations are immutable. Use a reversal or a new allocation.");
        if (ChangeTracker.Entries<CustomerPaymentReversal>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<CustomerCreditNote>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Customer payment reversals and credit notes are immutable financial history.");
        if (ChangeTracker.Entries<CustomerInvoiceItemTaxComponent>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Invoice tax snapshots are immutable.");
        if (ChangeTracker.Entries<DeliveryStatusHistory>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<SellingRateApprovalHistory>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Distribution decision history is immutable.");
        if (ChangeTracker.Entries<WorkerAttendanceEvent>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Attendance events are immutable. Correct attendance through the approval workflow.");
        if (ChangeTracker.Entries<WorkerLeaveBalanceEntry>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Leave balance entries are immutable. Correct balances with a compensating entry.");
        if (ChangeTracker.Entries<WorkerIncentiveCalculationLine>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Incentive calculation lines are immutable snapshots.");
        if (ChangeTracker.Entries<WorkerPayrollApproval>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Payroll approval history is immutable.");
        if (ChangeTracker.Entries<ExpenseApprovalHistory>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Expense approval history is immutable.");
        if (ChangeTracker.Entries<ExpensePayment>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Expense payments are immutable; reverse them with a separate transaction.");
        if (ChangeTracker.Entries<ExpensePaymentReversal>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Expense payment reversals are immutable.");
        if (ChangeTracker.Entries<RecurringExpenseOccurrence>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Recurring expense occurrences are immutable.");
        if (ChangeTracker.Entries<ExpenseBudgetRevision>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Expense budget revisions are immutable.");
        if (ChangeTracker.Entries<ExpenseReportFinalization>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Finalized expense report snapshots are immutable.");
        if (ChangeTracker.Entries<BeneficiaryBankAccountHistory>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Bank account history is immutable.");
        if (ChangeTracker.Entries<BankPaymentApprovalHistory>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Bank payment approval history is immutable.");
        if (ChangeTracker.Entries<BankPaymentReconciliation>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Bank payment reconciliation history is immutable.");
        if (ChangeTracker.Entries<BankPaymentLateConfirmation>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Late bank confirmation history is immutable.");
        if (ChangeTracker.Entries<BankSubmissionRecord>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Bank submission records are immutable.");
        if (ChangeTracker.Entries<FarmerPortalSecurityEvent>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Farmer portal security events are immutable.");
        if (ChangeTracker.Entries<FarmerSupportTicketStatusHistory>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Farmer support ticket status history is immutable.");
        if (ChangeTracker.Entries<AuditEvent>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<AuditEventDetail>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<AuditIntegrityRecord>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Central audit events, details and integrity records are append-only.");
        if (ChangeTracker.Entries<AuditIntegrityRecord>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Audit integrity chain records are append-only.");
        if (ChangeTracker.Entries<PermissionChangeHistory>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<RoleAssignmentHistory>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<ApprovalDecision>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<ApprovalHistory>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<SecurityEvent>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<SecurityAlertReview>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<ComplianceReview>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<RetentionExecutionHistory>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Module 19 decision and event history is append-only.");
        if (ChangeTracker.Entries<ComplianceEvidence>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Compliance evidence metadata is immutable; upload a new evidence record or follow an approved retention workflow.");
        if (ChangeTracker.Entries<BackupJobRecord>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<BackupVerification>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<RestoreTestRecord>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Backup and restore observations are immutable records.");
        if (ChangeTracker.Entries<FarmerSupportTicketMessage>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Farmer support ticket messages are immutable.");
    }

    private void EnqueueFarmerPortalEvents()
    {
        ChangeTracker.DetectChanges();
        var events = new List<FarmerPortalOutboxEvent>();
        foreach (var entry in ChangeTracker.Entries<MilkCollection>().Where(x => x.State == EntityState.Added))
            events.Add(NewPortalEvent(entry.Entity.TenantId, entry.Entity.FarmerId, FarmerPortalNotificationType.CollectionRecorded, entry.Entity.Id));
        foreach (var entry in ChangeTracker.Entries<MilkCollectionCorrection>().Where(x => x.Entity.Status == MilkCollectionCorrectionStatus.Applied
                     && (x.State == EntityState.Added || x.Property(y => y.Status).OriginalValue != MilkCollectionCorrectionStatus.Applied)))
        {
            var collection = MilkCollections.Local.SingleOrDefault(x => x.Id == entry.Entity.MilkCollectionId);
            if (collection is not null) events.Add(NewPortalEvent(entry.Entity.TenantId, collection.FarmerId,
                FarmerPortalNotificationType.CollectionCorrected, entry.Entity.Id));
        }
        foreach (var entry in ChangeTracker.Entries<MilkQualityDecision>().Where(x => x.State == EntityState.Added))
        {
            var collection = MilkCollections.Local.SingleOrDefault(x => x.Id == entry.Entity.MilkCollectionId);
            if (collection is not null) events.Add(NewPortalEvent(entry.Entity.TenantId, collection.FarmerId,
                FarmerPortalNotificationType.QualityUpdated, entry.Entity.Id));
        }
        foreach (var entry in ChangeTracker.Entries<FarmerSettlement>().Where(x => x.Entity.Status == FarmerSettlementStatus.Finalized
                     && (x.State == EntityState.Added || x.Property(y => y.Status).OriginalValue != FarmerSettlementStatus.Finalized)))
            events.Add(NewPortalEvent(entry.Entity.TenantId, entry.Entity.FarmerId, FarmerPortalNotificationType.SettlementFinalized, entry.Entity.Id));
        foreach (var entry in ChangeTracker.Entries<FarmerPayment>().Where(x => x.State == EntityState.Added))
            events.Add(NewPortalEvent(entry.Entity.TenantId, entry.Entity.FarmerId, FarmerPortalNotificationType.PaymentConfirmed, entry.Entity.Id));
        foreach (var entry in ChangeTracker.Entries<FarmerAdvanceRecovery>().Where(x => x.State == EntityState.Added))
            events.Add(NewPortalEvent(entry.Entity.TenantId, entry.Entity.FarmerId, FarmerPortalNotificationType.AdvanceRecoveryPosted, entry.Entity.Id));
        foreach (var entry in ChangeTracker.Entries<FarmerCreditRecovery>().Where(x => x.State == EntityState.Added))
            events.Add(NewPortalEvent(entry.Entity.TenantId, entry.Entity.FarmerId, FarmerPortalNotificationType.FeedCreditRecoveryPosted, entry.Entity.Id));
        foreach (var entry in ChangeTracker.Entries<AnimalHealthAlert>().Where(x => x.State == EntityState.Added))
            events.Add(NewPortalEvent(entry.Entity.TenantId, entry.Entity.FarmerId, FarmerPortalNotificationType.LivestockHealthAlert, entry.Entity.Id));

        var alreadyTracked = ChangeTracker.Entries<FarmerPortalOutboxEvent>().Select(x => x.Entity.EventKey).ToHashSet(StringComparer.Ordinal);
        foreach (var item in events.DistinctBy(x => x.EventKey).Where(x => !alreadyTracked.Contains(x.EventKey)))
            FarmerPortalOutboxEvents.Add(item);
    }

    private static FarmerPortalOutboxEvent NewPortalEvent(Guid tenantId, Guid farmerId,
        FarmerPortalNotificationType type, Guid sourceId)
    {
        var typeKey = type.ToString();
        return new FarmerPortalOutboxEvent { TenantId = tenantId, FarmerId = farmerId, Type = type,
            SourceRecordId = sourceId, EventKey = $"{typeKey}:{sourceId:N}", CreatedAtUtc = DateTimeOffset.UtcNow };
    }

    public override int SaveChanges() => SaveChanges(true);
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
        => SaveChangesAsync(acceptAllChangesOnSuccess, CancellationToken.None).GetAwaiter().GetResult();
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => SaveChangesAsync(true, cancellationToken);
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnqueueFarmerPortalEvents();
        EnqueueCentralAuditEvents();
        PrepareApplicationUserTenantKeys();
        PrepareSaasRowVersions();
        var saasLimitChanges = GetSaasLimitChanges();
        var hasAuditEvents = ChangeTracker.Entries<AuditEvent>().Any(x => x.State == EntityState.Added);
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? ownedTransaction = null;
        if ((saasLimitChanges.Count > 0 || hasAuditEvents) && Database.IsRelational() && Database.CurrentTransaction is null)
            ownedTransaction = await Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            if (hasAuditEvents)
            {
                var chainTenants = ChangeTracker.Entries<AuditEvent>().Where(x => x.State == EntityState.Added)
                    .Select(x => x.Entity.TenantId).Distinct().ToArray();
                await AcquireAuditChainLocksAsync(chainTenants, cancellationToken);
                await PrepareAuditIntegrityRecordsAsync(cancellationToken);
            }
            if (saasLimitChanges.Count > 0)
            {
                await AcquireSaasLimitLocksAsync(saasLimitChanges.Keys, cancellationToken);
                await EnforceSaasLimitsAsync(saasLimitChanges, cancellationToken);
                PrepareSaasRowVersions();
            }
            ValidateTenantWrites();
            await ValidateRestrictedTenantWritesAsync(cancellationToken);
            ValidateImmutableMilkLedger();
            var affected = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            if (ownedTransaction is not null) await ownedTransaction.CommitAsync(cancellationToken);
            return affected;
        }
        catch
        {
            if (ownedTransaction is not null) await ownedTransaction.RollbackAsync(cancellationToken);
            throw;
        }
        finally
        {
            if (ownedTransaction is not null) await ownedTransaction.DisposeAsync();
        }
    }
}
