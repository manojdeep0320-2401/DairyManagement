using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Abstractions;

public interface IFarmerAdvanceService
{
    Task<FarmerAdvancePage> SearchAsync(string? search, FarmerAdvanceStatus? status, Guid? farmerId,
        int page, int pageSize, CancellationToken cancellationToken);
    Task<FarmerAdvanceDetails?> GetAsync(Guid advanceId, CancellationToken cancellationToken);
    Task<FarmerAdvanceDetails> CreateAsync(Guid farmerId, CreateFarmerAdvanceRequest request, CancellationToken cancellationToken);
    Task<FarmerAdvanceDetails> UpdateAsync(Guid advanceId, UpdateFarmerAdvanceRequest request, CancellationToken cancellationToken);
    Task<FarmerAdvanceDetails> SubmitAsync(Guid advanceId, string expectedRowVersion, CancellationToken cancellationToken);
    Task<FarmerAdvanceDetails> ReviewAsync(Guid advanceId, ReviewFarmerAdvanceRequest request, CancellationToken cancellationToken);
    Task CancelAsync(Guid advanceId, string expectedRowVersion, CancellationToken cancellationToken);
    Task<FarmerAdvanceDisbursementDetails> RecordDisbursementAsync(Guid advanceId,
        RecordFarmerAdvanceDisbursementRequest request, CancellationToken cancellationToken);
    Task<FarmerAdvancePlanDetails> SetRecoveryPlanAsync(Guid advanceId,
        SetFarmerAdvanceRecoveryPlanRequest request, CancellationToken cancellationToken);
    Task<FarmerAdvanceRecoveryDetails> RecordManualRepaymentAsync(Guid advanceId,
        RecordFarmerAdvanceRepaymentRequest request, CancellationToken cancellationToken);
    Task<FarmerAdvanceReversalDetails> RequestReversalAsync(Guid advanceId, Guid recoveryId,
        RequestFarmerAdvanceReversalRequest request, CancellationToken cancellationToken);
    Task<FarmerAdvanceReversalDetails> ReviewReversalAsync(Guid reversalId,
        ReviewFarmerAdvanceReversalRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<FarmerAdvanceRecoveryDetails>> GetRecoveriesAsync(Guid advanceId, CancellationToken cancellationToken);
    Task<IReadOnlyList<FarmerAdvanceReversalDetails>> GetPendingReversalsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<FarmerAdvanceListItem>> GetForFarmerAsync(Guid farmerId, CancellationToken cancellationToken);
    Task<FarmerAdvanceBalance?> GetBalanceAsync(Guid farmerId, CancellationToken cancellationToken);
    Task<FarmerAdvanceDashboardSummary> GetDashboardAsync(CancellationToken cancellationToken);
    Task<DashboardPage<FarmerAdvanceListItem>> GetOutstandingReportAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<DashboardPage<FarmerAdvanceRecoveryReportRow>> GetRecoveryReportAsync(DateOnly? from, DateOnly? to,
        int page, int pageSize, CancellationToken cancellationToken);
}

public interface IFarmerAdvanceRecoveryService
{
    Task<IReadOnlyList<FarmerAdvanceRecoveryPreview>> PreviewSettlementAsync(Guid farmerId,
        DateOnly cycleStart, decimal availablePayable, CancellationToken cancellationToken);
    Task<IReadOnlyList<FarmerAdvanceRecoveryDetails>> PostSettlementRecoveriesAsync(Guid settlementId,
        Guid farmerId, DateOnly cycleStart, decimal availablePayable, string actorId, CancellationToken cancellationToken);
    Task<decimal> GetSettlementRecoveryTotalAsync(Guid settlementId, CancellationToken cancellationToken);
}
