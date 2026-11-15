using System.Security.Claims;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Identity;

public static class FarmerPortalCookieDefaults
{
    public const string Scheme = "FarmerPortalCookie";
}

public sealed class FarmerPortalCookieEvents(UserManager<ApplicationUser> users, ApplicationDbContext db,
    IFarmerPortalAuthenticationService portal) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        var userId = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var sessionId = Guid.TryParse(principal?.FindFirstValue("portalSessionId"), out var session) ? session : (Guid?)null;
        var user = userId is null ? null : await users.FindByIdAsync(userId);
        var valid = user is { IsActive: true } && userId is not null && sessionId.HasValue
            && principal?.IsInRole(DairyRoles.FarmerPortal) == true
            && await users.IsInRoleAsync(user!, DairyRoles.FarmerPortal)
            && await portal.ValidateSessionAsync(sessionId.Value, userId, context.HttpContext.RequestAborted);
        if (valid)
        {
            var resolved = await portal.GetContextAsync(sessionId!.Value, false, context.HttpContext.RequestAborted);
            valid = Guid.TryParse(principal?.FindFirstValue("portalAccountId"), out var accountId)
                && accountId == resolved.PortalAccountId
                && ClaimGuid(principal, "membershipid") == resolved.MembershipId
                && ClaimGuid(principal, "tenantid") == resolved.TenantId
                && ClaimGuid(principal, "farmerid") == resolved.FarmerId;
            if (valid)
            {
                var account = await db.FarmerPortalAccounts.AsNoTracking().SingleOrDefaultAsync(x =>
                    x.Id == accountId && x.IdentityUserId == user!.Id && x.IsActive, context.HttpContext.RequestAborted);
                if (account is null) valid = false;
                else
                {
                    var identity = principal!.Identity as ClaimsIdentity;
                    var old = identity?.FindFirst("farmerculture");
                    if (old is not null) identity!.RemoveClaim(old);
                    identity?.AddClaim(new Claim("farmerculture", account.PreferredCulture));
                }
            }
        }
        if (valid) return;
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(FarmerPortalCookieDefaults.Scheme);
    }

    private static Guid? ClaimGuid(ClaimsPrincipal? principal, string name)
        => Guid.TryParse(principal?.FindFirstValue(name), out var value) ? value : null;
}
