using System.ComponentModel.DataAnnotations;

namespace DairyManagement.Web.ViewModels;

public sealed class LoginViewModel
{
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}
public sealed class ForgotPasswordViewModel { [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = ""; }
public sealed class ResetPasswordViewModel
{
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
    [Required] public string Token { get; set; } = "";
    [Required, MinLength(12), DataType(DataType.Password)] public string NewPassword { get; set; } = "";
    [Required, Compare(nameof(NewPassword)), DataType(DataType.Password)] public string ConfirmPassword { get; set; } = "";
}
public sealed class ChangePasswordViewModel
{
    [Required, DataType(DataType.Password)] public string CurrentPassword { get; set; } = "";
    [Required, MinLength(12), DataType(DataType.Password)] public string NewPassword { get; set; } = "";
    [Required, Compare(nameof(NewPassword)), DataType(DataType.Password)] public string ConfirmPassword { get; set; } = "";
}
public sealed class CreateUserViewModel
{
    [Required, StringLength(160, MinimumLength = 2)] public string FullName { get; set; } = "";
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
    [Phone, StringLength(32)] public string? PhoneNumber { get; set; }
    [Required, MinLength(12), DataType(DataType.Password)] public string InitialPassword { get; set; } = "";
    [Required] public string Role { get; set; } = "Collector";
    public Guid? TenantId { get; set; }
}
public sealed class EditUserViewModel
{
    public string Id { get; set; } = "";
    [Required, StringLength(160, MinimumLength = 2)] public string FullName { get; set; } = "";
    [Phone, StringLength(32)] public string? PhoneNumber { get; set; }
    [Required] public string Role { get; set; } = "Collector";
    public Guid? TenantId { get; set; }
}
