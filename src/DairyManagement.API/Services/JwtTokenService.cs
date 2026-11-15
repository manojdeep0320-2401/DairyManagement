using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace DairyManagement.API.Services;

public sealed class JwtTokenService(IConfiguration configuration, UserManager<ApplicationUser> users, ApplicationDbContext db,
    IFarmerPortalAuthenticationService? farmerPortal = null)
{
    private readonly string _issuer = configuration["Jwt:Issuer"] ?? "DairyManagement.API";
    private readonly string _audience = configuration["Jwt:Audience"] ?? "DairyManagement.Clients";
    private readonly string _key = configuration["Jwt:SigningKey"] ?? throw new InvalidOperationException("Set Jwt:SigningKey with user-secrets or a deployment secret.");

    public async Task<TokenResponse> IssueAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        var rolesForUser = await users.GetRolesAsync(user);
        if (rolesForUser.Contains(DairyRoles.FarmerPortal))
            throw new UnauthorizedAccessException("Farmer portal identities must use mobile OTP authentication.");
        if (rolesForUser.Contains(DairyRoles.SuperAdmin))
            throw new UnauthorizedAccessException("Platform administrators must use the MFA-protected platform console.");
        if (_key.Length < 32) throw new InvalidOperationException("Jwt:SigningKey must contain at least 32 characters.");
        var now = DateTimeOffset.UtcNow;
        var accessExpiry = now.AddMinutes(15);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id), new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.FullName), new(JwtRegisteredClaimNames.Email, user.Email ?? ""),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };
        if (user.TenantId is Guid tenantId) claims.Add(new Claim("tenantid", tenantId.ToString()));
        foreach (var role in await users.GetRolesAsync(user)) claims.Add(new Claim(ClaimTypes.Role, role));
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_key)), SecurityAlgorithms.HmacSha256);
        var jwt = new JwtSecurityToken(_issuer, _audience, claims, now.UtcDateTime, accessExpiry.UtcDateTime, credentials);
        var rawRefresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var refreshExpiry = now.AddDays(14);
        db.RefreshTokens.Add(new RefreshToken { UserId = user.Id, TokenHash = Hash(rawRefresh), CreatedAt = now, ExpiresAt = refreshExpiry });
        await db.SaveChangesAsync(cancellationToken);
        var summary = new UserSummary(user.Id, user.FullName, user.Email ?? "", user.PhoneNumber, user.IsActive, user.TenantId, (await users.GetRolesAsync(user)).ToArray());
        return new TokenResponse(new JwtSecurityTokenHandler().WriteToken(jwt), accessExpiry, rawRefresh, refreshExpiry, summary);
    }

    public async Task<TokenResponse> IssueFarmerPortalAsync(ApplicationUser user, Guid sessionId, CancellationToken cancellationToken)
    {
        if (!user.IsActive || !await users.IsInRoleAsync(user, DairyRoles.FarmerPortal))
            throw new UnauthorizedAccessException("Farmer portal account is unavailable.");
        var context = await (farmerPortal ?? throw new InvalidOperationException("Farmer portal authentication is unavailable."))
            .GetContextAsync(sessionId, false, cancellationToken);
        if (context.IdentityUserId != user.Id) throw new UnauthorizedAccessException("Farmer portal session is invalid.");
        if (_key.Length < 32) throw new InvalidOperationException("Jwt:SigningKey must contain at least 32 characters.");
        var now = DateTimeOffset.UtcNow; var accessExpiry = now.AddMinutes(15);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id), new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.FullName), new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new("portalSessionId", sessionId.ToString()), new("portalAccountId", context.PortalAccountId.ToString()),
            new("portalAccess", "farmer")
        };
        if (context.MembershipId is Guid membershipId) claims.Add(new Claim("membershipid", membershipId.ToString()));
        if (context.TenantId is Guid tenantId) claims.Add(new Claim("tenantid", tenantId.ToString()));
        if (context.FarmerId is Guid farmerId) claims.Add(new Claim("farmerid", farmerId.ToString()));
        claims.Add(new Claim(ClaimTypes.Role, DairyRoles.FarmerPortal));
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_key)), SecurityAlgorithms.HmacSha256);
        var jwt = new JwtSecurityToken(_issuer, _audience, claims, now.UtcDateTime, accessExpiry.UtcDateTime, credentials);
        var rawRefresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)); var refreshExpiry = now.AddDays(14);
        db.RefreshTokens.Add(new RefreshToken { UserId = user.Id, TokenHash = Hash(rawRefresh), CreatedAt = now,
            ExpiresAt = refreshExpiry, FarmerPortalSessionId = sessionId });
        await db.SaveChangesAsync(cancellationToken);
        var summary = new UserSummary(user.Id, user.FullName, user.Email ?? "", user.PhoneNumber, user.IsActive,
            context.TenantId, [DairyRoles.FarmerPortal]);
        return new TokenResponse(new JwtSecurityTokenHandler().WriteToken(jwt), accessExpiry, rawRefresh, refreshExpiry, summary);
    }

    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

