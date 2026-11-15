namespace DairyManagement.Core.Entities;

public sealed class CollectionRoute : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string RouteCode { get; set; }
    public required string RouteName { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }
    public required string CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }
}
