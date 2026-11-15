using DairyManagement.Core.Contracts;

namespace DairyManagement.Core.Abstractions;

public interface IFarmerSettlementService
{
    Task<DateOnly> GetTenantLocalBusinessDateAsync(CancellationToken cancellationToken);
    Task<FarmerSettlementFinancialDashboardSummary> GetFinancialDashboardSummaryAsync(
        DateOnly paymentFrom, DateOnly paymentTo, CancellationToken cancellationToken);
    Task<bool> CanRecordPaymentsAsync(CancellationToken cancellationToken);
    Task<bool> CanClearCollectionReviewAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<FarmerSettlementListItem>> GetForFarmerAsync(Guid farmerId, CancellationToken cancellationToken);
    Task<FarmerSettlementDetails?> GetAsync(Guid settlementId, CancellationToken cancellationToken);
    Task<FarmerSettlementDetails> CreateOrRefreshDraftAsync(Guid farmerId, DateOnly cycleAnchorDate, CancellationToken cancellationToken);
    Task<FarmerSettlementDetails> FinalizeAsync(Guid settlementId, string? expectedRowVersion, CancellationToken cancellationToken);
    Task<IReadOnlyList<FarmerCollectionReviewItem>> GetCollectionsRequiringReviewAsync(CancellationToken cancellationToken);
    Task ClearCollectionReviewAsync(Guid collectionId, string reason, string expectedRowVersion, CancellationToken cancellationToken);
    Task<FarmerSettlementAddendumDetails> RequestLateCollectionAddendumAsync(Guid collectionId,
        RequestFarmerSettlementAddendumRequest request, CancellationToken cancellationToken);
    Task<FarmerSettlementAddendumDetails> ReviewSettlementAddendumAsync(Guid addendumId,
        ReviewFarmerSettlementAddendumRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<FarmerSettlementAddendumDetails>> GetPendingSettlementAddendaAsync(CancellationToken cancellationToken);
    Task<FarmerPaymentDetails> RecordPaymentAsync(Guid settlementId, RecordFarmerPaymentRequest request, CancellationToken cancellationToken);
    Task<FarmerPaymentAdjustmentDetails> RequestReversalAsync(Guid paymentId, RequestFarmerPaymentReversalRequest request, CancellationToken cancellationToken);
    Task<FarmerPaymentAdjustmentDetails> ReviewReversalAsync(Guid adjustmentId, ReviewFarmerPaymentReversalRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<FarmerPaymentAdjustmentDetails>> GetPendingReversalsAsync(CancellationToken cancellationToken);
    Task<FarmerSettlementReversalDetails> RequestSettlementReversalAsync(Guid settlementId,
        RequestFarmerSettlementReversalRequest request, CancellationToken cancellationToken);
    Task<FarmerSettlementReversalDetails> ReviewSettlementReversalAsync(Guid reversalId,
        ReviewFarmerSettlementReversalRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<FarmerSettlementReversalDetails>> GetPendingSettlementReversalsAsync(CancellationToken cancellationToken);
}
