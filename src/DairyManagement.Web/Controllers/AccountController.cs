using System.Text;
using System.Security.Claims;
using System.Text.Json;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Web.Controllers;

public sealed class AccountController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
    IPasswordResetEmailSender emailSender, ILogger<AccountController> logger, ApplicationDbContext db,
    ISecurityComplianceService security) : Controller
{
    [HttpGet, Microsoft.AspNetCore.Authorization.AllowAnonymous]
    public IActionResult Login(string? returnUrl = null) => View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost, Microsoft.AspNetCore.Authorization.AllowAnonymous]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await users.FindByEmailAsync(model.Email);
        if (user is null || !user.IsActive)
        {
            await security.RecordSecurityEventAsync(new RecordSecurityEventCommand(user?.TenantId, user?.Id,
                "Authentication.LoginFailed", "Failed", SecuritySeverity.Low, model.Email), HttpContext.RequestAborted);
            ModelState.AddModelError(string.Empty, "Email or password is incorrect.");
            return View(model);
        }
        var result = await signIn.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            await security.RecordSecurityEventAsync(new RecordSecurityEventCommand(user.TenantId, user.Id,
                "Authentication.AccountLockedOut", "LockedOut", SecuritySeverity.High, user.Email), HttpContext.RequestAborted);
            ModelState.AddModelError(string.Empty, "This account is temporarily locked. Try again later.");
            return View(model);
        }
        if (result.RequiresTwoFactor)
            return RedirectToAction(nameof(LoginTwoFactor), new { model.ReturnUrl, model.RememberMe });
        if (!result.Succeeded)
        {
            await security.RecordSecurityEventAsync(new RecordSecurityEventCommand(user.TenantId, user.Id,
                "Authentication.LoginFailed", "Failed", SecuritySeverity.Low, user.Email), HttpContext.RequestAborted);
            ModelState.AddModelError(string.Empty, "Email or password is incorrect.");
            return View(model);
        }
        await security.RecordSecurityEventAsync(new RecordSecurityEventCommand(user.TenantId, user.Id,
            "Authentication.LoginSucceeded", "Succeeded", SecuritySeverity.Informational, user.Email), HttpContext.RequestAborted);
        user.LastLoginAt = DateTimeOffset.UtcNow;
        await users.UpdateAsync(user);
        if (await users.IsInRoleAsync(user, DairyRoles.SuperAdmin) && !user.TwoFactorEnabled)
            return RedirectToAction(nameof(EnablePlatformMfa));
        return Url.IsLocalUrl(model.ReturnUrl) ? LocalRedirect(model.ReturnUrl!) : RedirectToAction("Index", "Home");
    }

    [HttpGet, Microsoft.AspNetCore.Authorization.AllowAnonymous]
    public IActionResult LoginTwoFactor(string? returnUrl = null, bool rememberMe = false)
        => View(new TwoFactorLoginViewModel { ReturnUrl = returnUrl, RememberMe = rememberMe });

    [HttpPost, Microsoft.AspNetCore.Authorization.AllowAnonymous]
    public async Task<IActionResult> LoginTwoFactor(TwoFactorLoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var result = await signIn.TwoFactorAuthenticatorSignInAsync(model.Code.Replace(" ", "").Replace("-", ""), model.RememberMe, rememberClient: false);
        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "This account is temporarily locked. Try again later.");
            return View(model);
        }
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "The authenticator code is incorrect or expired.");
            return View(model);
        }
        var admin = await users.GetUserAsync(User);
        if (admin is not null) { admin.LastLoginAt = DateTimeOffset.UtcNow; await users.UpdateAsync(admin); }
        return Url.IsLocalUrl(model.ReturnUrl) ? LocalRedirect(model.ReturnUrl!) : RedirectToAction("Index", "PlatformSaas");
    }

    [HttpGet, Microsoft.AspNetCore.Authorization.Authorize(Roles = DairyRoles.SuperAdmin)]
    public async Task<IActionResult> EnablePlatformMfa()
    {
        var user = await users.GetUserAsync(User);
        if (user is null || !user.IsActive) return Challenge();
        if (user.TwoFactorEnabled) return RedirectToAction("Index", "PlatformSaas");
        var key = await users.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrWhiteSpace(key))
        {
            var reset = await users.ResetAuthenticatorKeyAsync(user);
            if (!reset.Succeeded) return Problem("Unable to start authenticator setup.");
            key = await users.GetAuthenticatorKeyAsync(user);
        }
        return View(new PlatformMfaSetupViewModel { AuthenticatorKey = FormatAuthenticatorKey(key ?? ""), AuthenticatorUri = BuildAuthenticatorUri(user.Email ?? user.UserName ?? "platform-admin", key ?? "") });
    }

    [HttpPost, Microsoft.AspNetCore.Authorization.Authorize(Roles = DairyRoles.SuperAdmin)]
    public async Task<IActionResult> EnablePlatformMfa(PlatformMfaSetupViewModel model)
    {
        var user = await users.GetUserAsync(User);
        if (user is null || !user.IsActive) return Challenge();
        if (user.TwoFactorEnabled) return RedirectToAction("Index", "PlatformSaas");
        var key = await users.GetAuthenticatorKeyAsync(user);
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(key)
            || !await users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, model.Code.Replace(" ", "").Replace("-", "")))
        {
            ModelState.AddModelError(nameof(model.Code), "Enter the current code from your authenticator app.");
            model.AuthenticatorKey = FormatAuthenticatorKey(key ?? "");
            model.AuthenticatorUri = BuildAuthenticatorUri(user.Email ?? user.UserName ?? "platform-admin", key ?? "");
            return View(model);
        }
        var enabled = await users.SetTwoFactorEnabledAsync(user, true);
        if (!enabled.Succeeded) { ModelState.AddModelError(string.Empty, "Could not enable MFA. Try again."); return View(model); }
        var recoveryCodes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        db.SaasAuditLogs.Add(new SaasAuditLog { ActorUserId = user.Id, Action = "PlatformMfaEnabled", EntityType = "ApplicationUser", EntityId = user.Id, Reason = "Authenticator-based MFA enrolled." });
        await db.SaveChangesAsync(HttpContext.RequestAborted);
        TempData["PlatformMfaRecoveryCodes"] = JsonSerializer.Serialize(recoveryCodes);
        await signIn.SignOutAsync();
        return RedirectToAction(nameof(PlatformMfaRecoveryCodes));
    }

    [HttpGet, Microsoft.AspNetCore.Authorization.AllowAnonymous]
    public IActionResult PlatformMfaRecoveryCodes()
    {
        var json = TempData["PlatformMfaRecoveryCodes"] as string;
        if (string.IsNullOrWhiteSpace(json)) return RedirectToAction(nameof(Login));
        return View("PlatformMfaRecoveryCodes", JsonSerializer.Deserialize<string[]>(json) ?? []);
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [HttpGet, Microsoft.AspNetCore.Authorization.AllowAnonymous]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [HttpPost, Microsoft.AspNetCore.Authorization.AllowAnonymous]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await users.FindByEmailAsync(model.Email);
        if (user is not null && user.IsActive)
        {
            var token = await users.GeneratePasswordResetTokenAsync(user);
            var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            var resetUrl = Url.Action(nameof(ResetPassword), "Account", new { email = user.Email, token = encoded }, Request.Scheme);
            try { await emailSender.SendAsync(user.Email!, resetUrl!, HttpContext.RequestAborted); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError("Password reset email delivery failed; check SMTP configuration.");
            }
        }
        TempData["Status"] = "If the account exists, password reset instructions have been sent.";
        return RedirectToAction(nameof(ForgotPassword));
    }

    [HttpGet, Microsoft.AspNetCore.Authorization.AllowAnonymous]
    public IActionResult ResetPassword(string? email, string? token) => View(new ResetPasswordViewModel { Email = email ?? "", Token = token ?? "" });

    [HttpPost, Microsoft.AspNetCore.Authorization.AllowAnonymous]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await users.FindByEmailAsync(model.Email);
        if (user is null || !user.IsActive) { ModelState.AddModelError(string.Empty, "The reset link is invalid or expired."); return View(model); }
        user.UpdatedAt = DateTimeOffset.UtcNow;
        try
        {
            var token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(model.Token));
            var result = await users.ResetPasswordAsync(user, token, model.NewPassword);
            if (result.Succeeded)
            {
                await RevokeRefreshSessionsAsync(user.Id);
                TempData["Status"] = "Password changed. You can now sign in.";
                return RedirectToAction(nameof(Login));
            }
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
        }
        catch (FormatException) { ModelState.AddModelError(string.Empty, "The reset link is invalid or expired."); }
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var user = await users.GetUserAsync(User);
        return user is null ? NotFound() : View(user);
    }

    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await users.GetUserAsync(User);
        if (user is null || !user.IsActive) return Challenge();
        user.UpdatedAt = DateTimeOffset.UtcNow;
        var result = await users.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }
        await RevokeRefreshSessionsAsync(user.Id);
        await signIn.RefreshSignInAsync(user);
        TempData["Status"] = "Password changed successfully.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpGet, Microsoft.AspNetCore.Authorization.AllowAnonymous]
    public IActionResult AccessDenied() => View();

    private Task<int> RevokeRefreshSessionsAsync(string userId) => db.RefreshTokens
        .Where(token => token.UserId == userId && token.RevokedAt == null)
        .ExecuteUpdateAsync(update => update.SetProperty(token => token.RevokedAt, DateTimeOffset.UtcNow), HttpContext.RequestAborted);

    private static string FormatAuthenticatorKey(string key) => string.Join(" ", Enumerable.Range(0, (key.Length + 3) / 4).Select(i => key.Substring(i * 4, Math.Min(4, key.Length - i * 4))));
    private static string BuildAuthenticatorUri(string account, string key)
    {
        var issuer = Uri.EscapeDataString("DairyFlow Platform");
        return $"otpauth://totp/{issuer}:{Uri.EscapeDataString(account)}?secret={Uri.EscapeDataString(key)}&issuer={issuer}&digits=6";
    }
}


