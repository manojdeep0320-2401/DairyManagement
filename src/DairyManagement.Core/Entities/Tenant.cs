namespace DairyManagement.Core.Entities;

public sealed class Tenant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string DairyName { get; set; }
    public required string TenantCode { get; set; }
    public required string OwnerName { get; set; }
    public required string MobileNumber { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? TaxRegistrationNumber { get; set; }
    public string? Village { get; set; }
    public string? District { get; set; }
    public string? State { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Legacy tenants remain operational until an audited platform assignment turns enforcement on.</summary>
    public bool SubscriptionEnforcementEnabled { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    /// <summary>UTC cutover; earlier collections are not automatically posted to the farmer ledger.</summary>
    public DateTimeOffset LedgerGoLiveAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
