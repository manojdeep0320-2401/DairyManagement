using DairyManagement.Core.Contracts;

namespace DairyManagement.Core.Abstractions;

public interface ICollectorRouteAssignmentService
{
    Task<CollectorRouteAssignmentPage> SearchAsync(Guid? collectorId, Guid? routeId, DairyManagement.Core.Entities.ShiftType? shiftType, bool? isActive, DateOnly? onDate, int page, int pageSize, CancellationToken cancellationToken);
    Task<CollectorRouteAssignmentItem> CreateAsync(CreateCollectorRouteAssignmentRequest request, CancellationToken cancellationToken);
    Task<bool> EndAsync(Guid id, EndCollectorRouteAssignmentRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<CollectorRouteAssignmentItem>> ForCollectorAsync(Guid collectorId, bool includeHistory, CancellationToken cancellationToken);
}
