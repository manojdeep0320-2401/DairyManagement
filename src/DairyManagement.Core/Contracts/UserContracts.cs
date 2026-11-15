using System.ComponentModel.DataAnnotations;

namespace DairyManagement.Core.Contracts;

public sealed record CreateUserRequest(
    [Required, StringLength(160, MinimumLength = 2)] string FullName,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Phone, StringLength(32)] string? PhoneNumber,
    [Required, MinLength(12)] string InitialPassword,
    Guid? TenantId,
    [Required] string Role);

public sealed record UpdateUserRequest(
    [Required, StringLength(160, MinimumLength = 2)] string FullName,
    [Phone, StringLength(32)] string? PhoneNumber,
    [Required] string Role);

public sealed record UserListItem(string Id, string FullName, string Email, string? PhoneNumber, bool IsActive, DateTimeOffset CreatedAt, DateTimeOffset? LastLoginAt, Guid? TenantId, IReadOnlyList<string> Roles);
public sealed record UserPage(IReadOnlyList<UserListItem> Items, int Page, int PageSize, int TotalCount);
public sealed record UpdateUserStatusRequest(bool IsActive);
public sealed record ChangePasswordRequest([Required] string CurrentPassword, [Required, MinLength(12)] string NewPassword);
public sealed record TenantCreateRequest([Required, StringLength(160)] string DairyName, [Required, RegularExpression("^[A-Za-z0-9-]{3,20}$")] string TenantCode, [Required, StringLength(160)] string OwnerName, [Required, Phone, StringLength(32)] string MobileNumber, [EmailAddress, StringLength(256)] string? Email, string? Address, string? Village, string? District, string? State);
public sealed record TenantUpdateRequest([Required, StringLength(160)] string DairyName, [Required, RegularExpression("^[A-Za-z0-9-]{3,20}$")] string TenantCode, [Required, StringLength(160)] string OwnerName, [Required, Phone, StringLength(32)] string MobileNumber, [EmailAddress, StringLength(256)] string? Email, string? Address, string? Village, string? District, string? State);
