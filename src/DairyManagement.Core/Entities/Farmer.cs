namespace DairyManagement.Core.Entities;

public sealed class Farmer : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string FarmerCode { get; set; }
    public required string FullName { get; set; }
    public string? FatherName { get; set; }
    public required string MobileNumber { get; set; }
    public string? AlternateMobileNumber { get; set; }
    public string? Address { get; set; }
    public required string Village { get; set; }
    public required string District { get; set; }
    public required string State { get; set; }
    public required string Pincode { get; set; }
    public DateOnly RegistrationDate { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Remarks { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }
    public required string CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }
}
