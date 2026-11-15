using DairyManagement.Core.Contracts;

namespace DairyManagement.Core.Abstractions;

public interface IVillageService
{
    Task<VillagePage> SearchAsync(string? search, bool? isActive, int page, int pageSize, CancellationToken cancellationToken);
    Task<VillageListItem?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<VillageListItem> CreateAsync(CreateVillageRequest request, CancellationToken cancellationToken);
    Task<VillageListItem?> UpdateAsync(Guid id, UpdateVillageRequest request, CancellationToken cancellationToken);
}
