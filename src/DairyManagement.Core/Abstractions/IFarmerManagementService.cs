using DairyManagement.Core.Contracts;

namespace DairyManagement.Core.Abstractions;

public interface IFarmerManagementService
{
    Task<FarmerDashboardSummary> DashboardAsync(CancellationToken cancellationToken);
    Task<FarmerPage> SearchAsync(string? search, string? village, bool? isActive, string? sortBy, bool descending, int page, int pageSize, CancellationToken cancellationToken);
    Task<FarmerDetails?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<FarmerDetails> CreateAsync(CreateFarmerRequest request, CancellationToken cancellationToken);
    Task<FarmerDetails?> UpdateAsync(Guid id, UpdateFarmerRequest request, CancellationToken cancellationToken);
    Task<bool> SetStatusAsync(Guid id, bool isActive, CancellationToken cancellationToken);
}
