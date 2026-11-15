using DairyManagement.Core.Contracts;

namespace DairyManagement.Core.Abstractions;

public interface ICollectorService
{
    Task<CollectorDashboardSummary> DashboardAsync(CancellationToken cancellationToken);
    Task<CollectorPage> SearchAsync(string? search, bool? isActive, string? village, Guid? routeId, string? sortBy, bool descending, int page, int pageSize, CancellationToken cancellationToken);
    Task<CollectorDetails?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<CollectorDetails> CreateAsync(CreateCollectorRequest request, CancellationToken cancellationToken);
    Task<CollectorDetails?> UpdateAsync(Guid id, UpdateCollectorRequest request, CancellationToken cancellationToken);
    Task<bool> SetStatusAsync(Guid id, bool isActive, CancellationToken cancellationToken);
    Task<CollectorDetails?> GetCurrentCollectorAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CollectorRouteSummary>> GetCurrentCollectorRoutesAsync(CancellationToken cancellationToken);
}
