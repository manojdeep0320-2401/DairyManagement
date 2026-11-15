using System.Security.Claims;
using DairyManagement.Core.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace DairyManagement.Data.Identity;

public sealed class ApplicationClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, ApplicationRole>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        foreach (var claim in identity.FindAll(ClaimTypes.Name).ToList()) identity.RemoveClaim(claim);
        identity.AddClaim(new Claim(ClaimTypes.Name, user.FullName));
        if (await userManager.IsInRoleAsync(user, DairyRoles.SuperAdmin))
            identity.AddClaim(new Claim("platformmfa", user.TwoFactorEnabled ? "true" : "false"));
        if (user.TenantId is Guid tenantId)
            identity.AddClaim(new Claim("tenantid", tenantId.ToString()));
        return identity;
    }
}


