using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Abstractions;

public interface IMilkQualityConfigurationService
{
    Task<IReadOnlyList<TenantQualityConfigurationDetails>> GetConfigurationHistoryAsync(CancellationToken cancellationToken);
    Task<TenantQualityConfigurationDetails?> GetConfigurationForDateAsync(DateOnly businessDate, CancellationToken cancellationToken);
    Task<TenantQualityConfigurationDetails> CreateConfigurationVersionAsync(TenantQualityConfigurationRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<MilkQualityStandardDetails>> GetStandardsAsync(MilkType? milkType, MilkQualityStandardStatus? status, CancellationToken cancellationToken);
    Task<MilkQualityStandardDetails?> GetStandardAsync(Guid standardId, CancellationToken cancellationToken);
    Task<MilkQualityStandardDetails?> GetEffectiveStandardAsync(MilkType milkType, DateOnly businessDate, CancellationToken cancellationToken);
    Task<MilkQualityStandardDetails> CreateStandardDraftAsync(MilkQualityStandardRequest request, CancellationToken cancellationToken);
    Task<MilkQualityStandardDetails> UpdateStandardDraftAsync(Guid standardId, MilkQualityStandardRequest request, CancellationToken cancellationToken);
    Task<MilkQualityStandardDetails> ApproveStandardAsync(Guid standardId, MilkQualityStandardApprovalRequest request, CancellationToken cancellationToken);
    Task<MilkQualityStandardDetails> RetireStandardAsync(Guid standardId, RetireMilkQualityStandardRequest request, CancellationToken cancellationToken);
}
