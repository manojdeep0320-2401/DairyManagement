using DairyManagement.Core.Contracts;

namespace DairyManagement.Core.Abstractions;

public interface IUserManagementService
{
    Task<UserPage> SearchAsync(string? search, Guid? tenantId, int page, int pageSize, CancellationToken cancellationToken);
    Task<UserListItem?> GetAsync(string id, Guid? tenantId, CancellationToken cancellationToken);
    Task<UserListItem> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken);
    Task<UserListItem?> UpdateAsync(string id, UpdateUserRequest request, Guid? tenantId, CancellationToken cancellationToken);
    Task<bool> SetActiveAsync(string id, bool isActive, Guid? tenantId, CancellationToken cancellationToken);
    Task<bool> AssignRoleAsync(string id, string role, Guid? tenantId, CancellationToken cancellationToken);
    Task<bool> RemoveRoleAsync(string id, string role, Guid? tenantId, CancellationToken cancellationToken);
}

