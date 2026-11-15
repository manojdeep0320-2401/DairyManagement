using DairyManagement.Core.Contracts;

namespace DairyManagement.Core.Abstractions;

public interface IRouteService
{
    Task<RoutePage> SearchAsync(string? search, bool? isActive, string? sortBy, bool descending, int page, int pageSize, CancellationToken cancellationToken);
    Task<RouteDetails?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<RouteDetails> CreateAsync(CreateRouteRequest request, CancellationToken cancellationToken);
    Task<RouteDetails?> UpdateAsync(Guid id, UpdateRouteRequest request, CancellationToken cancellationToken);
    Task<bool> SetStatusAsync(Guid id, bool isActive, CancellationToken cancellationToken);
    Task<bool> SetVillageAsync(Guid routeId, RouteVillageRequest request, CancellationToken cancellationToken);
    Task<bool> UpdateVillageAsync(Guid routeId, Guid villageId, UpdateRouteVillageRequest request, CancellationToken cancellationToken);
}
