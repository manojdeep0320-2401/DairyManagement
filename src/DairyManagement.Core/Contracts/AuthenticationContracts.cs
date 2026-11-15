using System.ComponentModel.DataAnnotations;

namespace DairyManagement.Core.Contracts;

public sealed record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);
public sealed record TokenResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt, UserSummary User);
public sealed record UserSummary(string Id, string FullName, string Email, string? PhoneNumber, bool IsActive, Guid? TenantId, IReadOnlyList<string> Roles);
public sealed record RefreshRequest([Required] string RefreshToken);
public sealed record ForgotPasswordRequest([Required, EmailAddress] string Email);
public sealed record ResetPasswordRequest([Required, EmailAddress] string Email, [Required] string Token, [Required, MinLength(12)] string NewPassword);
