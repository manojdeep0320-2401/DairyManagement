namespace DairyManagement.Core.Entities;

public sealed class TenantCodeCounter : ITenantOwnedEntity
{
    public Guid TenantId { get; set; }
    public required string CodeType { get; set; }
    public int LastValue { get; set; }
}
