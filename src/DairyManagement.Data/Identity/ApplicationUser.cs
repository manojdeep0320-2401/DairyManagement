using Microsoft.AspNetCore.Identity;

namespace DairyManagement.Data.Identity;

public sealed class ApplicationUser : IdentityUser
{
    public required string FullName { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }
    public Guid? TenantId { get; set; }
    /// <summary>Non-null key component for tenant-scoped actor foreign keys; empty only for platform accounts.</summary>
    public Guid TenantMembershipKey { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
}
