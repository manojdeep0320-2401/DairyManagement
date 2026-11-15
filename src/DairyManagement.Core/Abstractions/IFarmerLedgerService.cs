using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Abstractions;

public interface IFarmerLedgerService
{
    Task<FarmerLedgerPage?> GetLedgerAsync(Guid farmerId, DateOnly? from, DateOnly? to,
        FarmerLedgerEntryType? entryType, int page, int pageSize, CancellationToken cancellationToken);
    Task<FarmerLedgerBalance?> GetBalanceAsync(Guid farmerId, CancellationToken cancellationToken);
    Task<FarmerLedgerTenantBalanceSummary> GetTenantBalanceSummaryAsync(CancellationToken cancellationToken);
    Task<FarmerLedgerEntryDetails> SetOpeningBalanceAsync(Guid farmerId, SetFarmerOpeningBalanceRequest request,
        CancellationToken cancellationToken);
}
