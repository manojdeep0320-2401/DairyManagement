using System.ComponentModel.DataAnnotations;

namespace DairyManagement.Core.Contracts;

public sealed record CreateFarmerRequest(
    [Required, StringLength(160, MinimumLength = 2)] string FullName,
    [StringLength(160)] string? FatherName,
    [Required, StringLength(20)] string MobileNumber,
    [StringLength(20)] string? AlternateMobileNumber,
    [StringLength(500)] string? Address,
    [Required, StringLength(120)] string Village,
    [Required, StringLength(120)] string District,
    [Required, StringLength(100)] string State,
    [Required, RegularExpression("^[0-9]{6}$")] string Pincode,
    DateOnly RegistrationDate,
    [StringLength(1000)] string? Remarks);

public sealed record UpdateFarmerRequest(
    [Required, StringLength(160, MinimumLength = 2)] string FullName,
    [StringLength(160)] string? FatherName,
    [Required, StringLength(20)] string MobileNumber,
    [StringLength(20)] string? AlternateMobileNumber,
    [StringLength(500)] string? Address,
    [Required, StringLength(120)] string Village,
    [Required, StringLength(120)] string District,
    [Required, StringLength(100)] string State,
    [Required, RegularExpression("^[0-9]{6}$")] string Pincode,
    DateOnly RegistrationDate,
    [StringLength(1000)] string? Remarks);

public sealed record FarmerStatusRequest(bool IsActive);

public sealed record FarmerListItem(
    Guid Id,
    string FarmerCode,
    string FullName,
    string MobileNumber,
    string Village,
    DateOnly RegistrationDate,
    bool IsActive);

public sealed record FarmerDetails(
    Guid Id,
    string FarmerCode,
    string FullName,
    string? FatherName,
    string MobileNumber,
    string? AlternateMobileNumber,
    string? Address,
    string Village,
    string District,
    string State,
    string Pincode,
    DateOnly RegistrationDate,
    bool IsActive,
    string? Remarks,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

public sealed record FarmerPage(IReadOnlyList<FarmerListItem> Items, int Page, int PageSize, int TotalCount);
public sealed record FarmerDashboardSummary(int TotalCount, int ActiveCount, int InactiveCount, IReadOnlyList<FarmerListItem> RecentFarmers);
