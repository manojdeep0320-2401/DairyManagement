namespace DairyManagement.Core.Entities;

public sealed class CollectorRouteAssignment : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CollectorId { get; set; }
    public Guid RouteId { get; set; }
    public ShiftType ShiftType { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public string? EndedBy { get; set; }
}
