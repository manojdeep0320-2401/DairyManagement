namespace DairyManagement.Core.Entities;

public sealed class Collector : TenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string? ApplicationUserId { get; set; }
    public required string CollectorCode { get; set; }
    public required string FullName { get; set; }
    public string? FatherName { get; set; }
    public required string MobileNumber { get; set; }
    public string? AlternateMobileNumber { get; set; }
    public string? Address { get; set; }
    public string? Village { get; set; }
    public string? District { get; set; }
    public string? State { get; set; }
    public string? Pincode { get; set; }
    public DateOnly JoiningDate { get; set; }
    public EmploymentType EmploymentType { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Remarks { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }
    public required string CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }
}
