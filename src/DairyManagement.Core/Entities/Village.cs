namespace DairyManagement.Core.Entities;

public sealed class Village : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string VillageName { get; set; }
    public required string District { get; set; }
    public required string State { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }
    public required string CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }
}
