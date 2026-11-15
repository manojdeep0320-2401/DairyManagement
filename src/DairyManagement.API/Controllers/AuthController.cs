using System.Security.Claims;
using System.Text;
using DairyManagement.API.Services;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.API.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
    ApplicationDbContext db, JwtTokenService tokens, IPasswordResetEmailSender emailSender,
    IConfiguration configuration, ILogger<AuthController> logger, IFarmerPortalAuthenticationService? farmerPortal = null,
    ISecurityComplianceService? security = null) : ControllerBase
{
    [AllowAnonymous, HttpPost("login")]
    public async Task<ActionResult<TokenResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is null || !await IsAccountActiveAsync(user, cancellationToken))
        {
            if (security is not null) await security.RecordSecurityEventAsync(new RecordSecurityEventCommand(user?.TenantId,
                user?.Id, "Authentication.LoginFailed", "Failed", SecuritySeverity.Low, request.Email), cancellationToken);
            return Unauthorized(new { message = "Email or password is incorrect." });
        }
        if (await users.IsInRoleAsync(user, DairyRoles.SuperAdmin))
            return Unauthorized(new { message = "Platform administrators must sign in through the MFA-protected platform console." });
        var result = await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            if (security is not null) await security.RecordSecurityEventAsync(new RecordSecurityEventCommand(user.TenantId,
                user.Id, "Authentication.AccountLockedOut", "LockedOut", SecuritySeverity.High, user.Email), cancellationToken);
            return Unauthorized(new { message = "Account is temporarily locked. Try again later." });
        }
        if (!result.Succeeded)
        {
            if (security is not null) await security.RecordSecurityEventAsync(new RecordSecurityEventCommand(user.TenantId,
                user.Id, "Authentication.LoginFailed", "Failed", SecuritySeverity.Low, user.Email), cancellationToken);
            return Unauthorized(new { message = "Email or password is incorrect." });
        }
        if (security is not null) await security.RecordSecurityEventAsync(new RecordSecurityEventCommand(user.TenantId,
            user.Id, "Authentication.LoginSucceeded", "Succeeded", SecuritySeverity.Informational, user.Email), cancellationToken);
        user.LastLoginAt = DateTimeOffset.UtcNow;
        await users.UpdateAsync(user);
        return Ok(await tokens.IssueAsync(user, cancellationToken));
    }

    [AllowAnonymous, HttpPost("refresh-token")]
    public async Task<ActionResult<TokenResponse>> Refresh(RefreshRequest request, CancellationToken cancellationToken)
    {
        var hash = JwtTokenService.Hash(request.RefreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(x => x.TokenHash == hash, cancellationToken);
        if (stored is null || stored.ExpiresAt <= DateTimeOffset.UtcNow || stored.RevokedAt is not null)
            return Unauthorized(new { message = "Refresh token is invalid or expired." });
        var user = await users.FindByIdAsync(stored.UserId);
        if (user is null || !await IsAccountActiveAsync(user, cancellationToken)) return Unauthorized(new { message = "Refresh token is invalid or expired." });
        if (await users.IsInRoleAsync(user, DairyRoles.SuperAdmin)) return Unauthorized(new { message = "Platform administrator API sessions are not available." });
        var now = DateTimeOffset.UtcNow;
        var revoked = await db.RefreshTokens.Where(x => x.Id == stored.Id && x.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), cancellationToken);
        if (revoked != 1) return Unauthorized(new { message = "Refresh token is invalid or expired." });
        TokenResponse response;
        if (stored.FarmerPortalSessionId is Guid portalSessionId)
            response = await tokens.IssueFarmerPortalAsync(user, portalSessionId, cancellationToken);
        else response = await tokens.IssueAsync(user, cancellationToken);
        var replacement = await db.RefreshTokens.SingleAsync(x => x.TokenHash == JwtTokenService.Hash(response.RefreshToken), cancellationToken);
        stored.ReplacedByTokenId = replacement.Id;
        await db.SaveChangesAsync(cancellationToken);
        return Ok(response);
    }

    [Authorize, HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (userId is not null)
        {
            if (Guid.TryParse(User.FindFirstValue("portalSessionId"), out var portalSessionId))
            {
                try { if (farmerPortal is not null) await farmerPortal.RevokeSessionAsync(portalSessionId, cancellationToken); }
                catch (UnauthorizedAccessException) { }
                await db.RefreshTokens.Where(x => x.UserId == userId && x.FarmerPortalSessionId == portalSessionId && x.RevokedAt == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, DateTimeOffset.UtcNow), cancellationToken);
            }
            else await db.RefreshTokens.Where(x => x.UserId == userId && x.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, DateTimeOffset.UtcNow), cancellationToken);
        }
        return NoContent();
    }

    [AllowAnonymous, HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        const string response = "If the account exists, password reset instructions have been sent.";
        var user = await users.FindByEmailAsync(request.Email);
        if (user is null || !user.IsActive) return Ok(new { message = response });
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var baseUrl = configuration["App:PublicBaseUrl"]?.TrimEnd('/') ?? $"{Request.Scheme}://{Request.Host}";
        var link = $"{baseUrl}/Account/ResetPassword?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(encoded)}";
        try { await emailSender.SendAsync(user.Email!, link, cancellationToken); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError("Password reset email delivery failed; check SMTP configuration.");
        }
        return Ok(new { message = response });
    }

    private async Task<bool> IsAccountActiveAsync(ApplicationUser user, CancellationToken cancellationToken) => user.IsActive && (!user.TenantId.HasValue || await db.Tenants.AnyAsync(x => x.Id == user.TenantId && x.IsActive, cancellationToken));

    [AllowAnonymous, HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is null || !user.IsActive) return BadRequest(new { message = "The reset request is invalid or expired." });
        user.UpdatedAt = DateTimeOffset.UtcNow;
        try
        {
            var token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Token));
            var result = await users.ResetPasswordAsync(user, token, request.NewPassword);
            if (result.Succeeded)
            {
                await RevokeRefreshSessionsAsync(user.Id, HttpContext.RequestAborted);
                return Ok(new { message = "Password updated." });
            }
        }
        catch (FormatException) { }
        return BadRequest(new { message = "The reset request is invalid or expired." });
    }

    [Authorize, HttpGet("me")]
    public async Task<IActionResult> Me() { var user = await users.GetUserAsync(User); if (user is null || !user.IsActive) return Unauthorized(); return Ok(new UserSummary(user.Id, user.FullName, user.Email ?? "", user.PhoneNumber, user.IsActive, user.TenantId, (await users.GetRolesAsync(user)).ToArray())); }

    [Authorize, HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        var user = await users.GetUserAsync(User);
        if (user is null || !user.IsActive) return Unauthorized();
        user.UpdatedAt = DateTimeOffset.UtcNow;
        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded) return BadRequest(new { errors = result.Errors.Select(x => x.Description) });
        await RevokeRefreshSessionsAsync(user.Id, HttpContext.RequestAborted);
        await users.UpdateSecurityStampAsync(user);
        return NoContent();
    }

    private Task<int> RevokeRefreshSessionsAsync(string userId, CancellationToken cancellationToken) => db.RefreshTokens
        .Where(token => token.UserId == userId && token.RevokedAt == null)
        .ExecuteUpdateAsync(update => update.SetProperty(token => token.RevokedAt, DateTimeOffset.UtcNow), cancellationToken);
}





