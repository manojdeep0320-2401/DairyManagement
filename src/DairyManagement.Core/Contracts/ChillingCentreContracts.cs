using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record CreateChillingCentreRequest(
    [Required, StringLength(24, MinimumLength = 2)] string CentreCode,
    [Required, StringLength(160, MinimumLength = 2)] string CentreName,
    [StringLength(500)] string? Address,
    [StringLength(120)] string? Village,
    [StringLength(120)] string? District,
    [StringLength(100)] string? State,
    [Range(typeof(decimal), "-90", "90")] decimal? Latitude,
    [Range(typeof(decimal), "-180", "180")] decimal? Longitude,
    [StringLength(20)] string? ContactNumber);

public sealed record UpdateChillingCentreRequest(
    [Required, StringLength(160, MinimumLength = 2)] string CentreName,
    [StringLength(500)] string? Address,
    [StringLength(120)] string? Village,
    [StringLength(120)] string? District,
    [StringLength(100)] string? State,
    [Range(typeof(decimal), "-90", "90")] decimal? Latitude,
    [Range(typeof(decimal), "-180", "180")] decimal? Longitude,
    [StringLength(20)] string? ContactNumber,
    bool IsActive,
    [Required] string ExpectedRowVersion);

public sealed record AssignChillingCentreStaffRequest(
    [Required, StringLength(450)] string UserId,
    [EnumDataType(typeof(ChillingCentreAssignmentType))] ChillingCentreAssignmentType AssignmentType);

public sealed record CreateMilkStorageTankRequest(
    [Required, StringLength(24, MinimumLength = 1)] string TankCode,
    [Required, StringLength(120, MinimumLength = 1)] string TankName,
    [Range(typeof(decimal), "0.001", "999999999")] decimal CapacityLitres,
    [EnumDataType(typeof(MilkTankCompatibilityPolicy))] MilkTankCompatibilityPolicy CompatibilityPolicy);

public sealed record UpdateMilkStorageTankRequest(
    [Required, StringLength(120, MinimumLength = 1)] string TankName,
    [Range(typeof(decimal), "0.001", "999999999")] decimal CapacityLitres,
    [EnumDataType(typeof(MilkTankCompatibilityPolicy))] MilkTankCompatibilityPolicy CompatibilityPolicy,
    bool IsActive,
    bool IsUnderMaintenance,
    [Required] string ExpectedRowVersion);

public sealed record ChillingCentreListItem(
    Guid Id, string CentreCode, string CentreName, string? District, string? State, bool IsActive,
    string? ManagerName, int ActiveTankCount);

public sealed record ChillingCentreDetails(
    Guid Id, string CentreCode, string CentreName, string? Address, string? Village, string? District,
    string? State, decimal? Latitude, decimal? Longitude, string? ContactNumber, bool IsActive,
    DateTimeOffset CreatedAtUtc, string CreatedBy, DateTimeOffset? UpdatedAtUtc, string? UpdatedBy,
    string RowVersion, IReadOnlyList<ChillingCentreStaffDetails> Staff,
    IReadOnlyList<MilkStorageTankDetails> Tanks, IReadOnlyList<OperationalAuditEntry> History);

public sealed record ChillingCentreStaffDetails(
    Guid AssignmentId, string UserId, string FullName, string Email,
    ChillingCentreAssignmentType AssignmentType, bool IsActive, DateTimeOffset AssignedAtUtc,
    string AssignedBy, DateTimeOffset? RevokedAtUtc, string? RevokedBy, string RowVersion);

public sealed record MilkStorageTankDetails(
    Guid Id, Guid ChillingCentreId, string CentreCode, string TankCode, string TankName,
    decimal CapacityLitres, MilkTankCompatibilityPolicy CompatibilityPolicy,
    bool IsActive, bool IsUnderMaintenance, DateTimeOffset CreatedAtUtc, string CreatedBy,
    DateTimeOffset? UpdatedAtUtc, string? UpdatedBy, string RowVersion);

public sealed record ChillingCentrePage(
    IReadOnlyList<ChillingCentreListItem> Items, int Page, int PageSize, int TotalCount);
