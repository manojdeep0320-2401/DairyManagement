using System.ComponentModel.DataAnnotations;

namespace DairyManagement.Web.ViewModels;

public sealed class TwoFactorLoginViewModel
{
    [Required, StringLength(10, MinimumLength = 6)] public string Code { get; set; } = "";
    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}

public sealed class PlatformMfaSetupViewModel
{
    public string AuthenticatorKey { get; set; } = "";
    public string AuthenticatorUri { get; set; } = "";
    [Required, StringLength(10, MinimumLength = 6)] public string Code { get; set; } = "";
}
