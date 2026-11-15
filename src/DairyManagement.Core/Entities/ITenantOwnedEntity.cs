namespace DairyManagement.Core.Entities;

/// <summary>Implement on every dairy-owned entity to inherit EF tenant query filters and write checks.</summary>
public interface ITenantOwnedEntity
{
    Guid TenantId { get; set; }
}

public abstract class TenantOwnedEntity : ITenantOwnedEntity
{
    public Guid TenantId { get; set; }
}
