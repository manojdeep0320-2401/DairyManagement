using System.Security.Cryptography;
using System.Text;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DairyManagement.Data.Operations;

public sealed class FarmerPortalTenantWriteScope : IFarmerPortalTenantWriteScope
{
    private Guid? _tenantId;
    public Guid? TenantId => _tenantId;
    public IDisposable Enter(Guid tenantId)
    {
        var previous = _tenantId;
        _tenantId = tenantId;
        return new ExitScope(() => _tenantId = previous);
    }

    private sealed class ExitScope(Action exit) : IDisposable
    {
        private Action? _exit = exit;
        public void Dispose() => Interlocked.Exchange(ref _exit, null)?.Invoke();
    }
}

public sealed class FarmerPortalOtpHasher : IFarmerPortalOtpHasher
{
    private readonly byte[] _key;
    public FarmerPortalOtpHasher(IConfiguration configuration, IHostEnvironment environment, ILogger<FarmerPortalOtpHasher> logger)
    {
        var configured = configuration["FarmerPortal:Otp:HmacKey"];
        if (string.IsNullOrWhiteSpace(configured) || Encoding.UTF8.GetByteCount(configured) < 32)
        {
            if (!environment.IsDevelopment())
                throw new InvalidOperationException("Configure FarmerPortal:Otp:HmacKey with at least 32 bytes in production secrets.");
            _key = RandomNumberGenerator.GetBytes(32);
            logger.LogWarning("Farmer portal OTP HMAC key is ephemeral. Configure FarmerPortal:Otp:HmacKey to preserve challenges across restarts.");
        }
        else _key = Encoding.UTF8.GetBytes(configured);
    }

    public string Hash(string value) => Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(value)));
    public bool Verify(string value, string expectedHash)
    {
        try
        {
            var expected = Convert.FromHexString(expectedHash);
            var actual = Convert.FromHexString(Hash(value));
            return expected.Length == actual.Length && CryptographicOperations.FixedTimeEquals(expected, actual);
        }
        catch (FormatException) { return false; }
    }
    public string NewCode() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    public string NewOpaqueToken() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
}

/// <summary>No credentials are bundled. Production delivery stays disabled until a provider is configured.</summary>
public sealed class ConfiguredFarmerPortalSmsProvider(IConfiguration configuration, IHostEnvironment environment,
    ILogger<ConfiguredFarmerPortalSmsProvider> logger) : IFarmerPortalSmsProvider
{
    public Task<bool> SendAsync(string destinationMobile, string message, CancellationToken ct)
    {
        if (environment.IsDevelopment() && configuration.GetValue<bool>("FarmerPortal:Sms:LogOtpInDevelopment"))
        {
            logger.LogWarning("Development-only SMS to {Mobile}: {Message}", Mask(destinationMobile), message);
            return Task.FromResult(true);
        }
        logger.LogInformation("Farmer portal SMS provider is not configured; OTP delivery is unavailable.");
        return Task.FromResult(false);
    }
    private static string Mask(string value) => value.Length <= 4 ? "****" : $"******{value[^4..]}";
}

public sealed class FarmerPortalAuthenticationService(ApplicationDbContext db, UserManager<ApplicationUser> users,
    IFarmerPortalOtpHasher otpHasher, IFarmerPortalSmsProvider sms, IFarmerPortalTenantWriteScope writeScope,
    ITenantContext tenantContext, ILogger<FarmerPortalAuthenticationService> logger) : IFarmerPortalAuthenticationService
{
    private static readonly TimeSpan OtpLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan RateWindow = TimeSpan.FromHours(1);
    private const int MaxAttempts = 5;
    private const int MaxPerMobilePerHour = 3;
    private const int MaxPerIpPerHour = 10;

    public async Task<FarmerPortalOtpRequestResult> RequestOtpAsync(RequestFarmerPortalOtpRequest request,
        Guid? authenticatedSessionId, string? remoteIp, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var rawToken = otpHasher.NewOpaqueToken();
        Guid? accountId = null;
        Guid? invitationId = null;
        Guid? tenantId = null;
        Guid? farmerId = null;
        string? mobile = null;
        var purpose = FarmerPortalOtpPurpose.Login;

        if (!string.IsNullOrWhiteSpace(request.InvitationToken))
        {
            var tokenHash = otpHasher.Hash(request.InvitationToken.Trim());
            var invitation = await db.FarmerPortalInvitations.IgnoreQueryFilters().SingleOrDefaultAsync(x =>
                x.TokenHash == tokenHash && x.ConsumedAtUtc == null && x.RevokedAtUtc == null && x.ExpiresAtUtc > now, ct);
            if (invitation is not null)
            {
                var farmer = await db.Farmers.IgnoreQueryFilters().SingleOrDefaultAsync(x =>
                    x.Id == invitation.FarmerId && x.TenantId == invitation.TenantId && x.IsActive, ct);
                var tenantActive = await db.Tenants.AnyAsync(x => x.Id == invitation.TenantId && x.IsActive, ct);
                if (farmer is not null && tenantActive)
                {
                    mobile = NormalizeMobile(farmer.MobileNumber);
                    tenantId = invitation.TenantId;
                    farmerId = farmer.Id;
                    invitationId = invitation.Id;
                    var account = await db.FarmerPortalAccounts.SingleOrDefaultAsync(x => x.NormalizedMobileNumber == mobile, ct);
                    if (authenticatedSessionId is Guid sessionId)
                    {
                        var session = await GetValidSessionAsync(sessionId, ct);
                        if (session is null) return GenericRequestResult(rawToken);
                        accountId = session.PortalAccountId;
                        purpose = FarmerPortalOtpPurpose.AddMembership;
                    }
                    else
                    {
                        accountId = account?.Id;
                        purpose = account is null ? FarmerPortalOtpPurpose.Enroll : FarmerPortalOtpPurpose.Login;
                    }
                }
            }
        }
        else if (string.IsNullOrWhiteSpace(request.InvitationToken) && !string.IsNullOrWhiteSpace(request.MobileNumber))
        {
            mobile = NormalizeMobile(request.MobileNumber);
            var account = await db.FarmerPortalAccounts.SingleOrDefaultAsync(x =>
                x.NormalizedMobileNumber == mobile && x.IsActive, ct);
            accountId = account?.Id;
        }
        else return new FarmerPortalOtpRequestResult(rawToken, GenericMessage);

        if (mobile is null) return new FarmerPortalOtpRequestResult(rawToken, GenericMessage);
        var destinationHash = otpHasher.Hash(mobile);
        var ipHash = string.IsNullOrWhiteSpace(remoteIp) ? null : otpHasher.Hash(remoteIp.Trim());
        var recent = await db.FarmerPortalOtpChallenges.AsNoTracking()
            .Where(x => x.CreatedAtUtc >= now - RateWindow && x.DestinationHash == destinationHash).ToListAsync(ct);
        if (recent.Any(x => x.CreatedAtUtc >= now - ResendCooldown) || recent.Count >= MaxPerMobilePerHour
            || (ipHash is not null && await db.FarmerPortalOtpChallenges.AsNoTracking().CountAsync(x =>
                x.RequestIpHash == ipHash && x.CreatedAtUtc >= now - RateWindow, ct) >= MaxPerIpPerHour))
            return new FarmerPortalOtpRequestResult(rawToken, GenericMessage);

        var code = otpHasher.NewCode();
        db.FarmerPortalOtpChallenges.Add(new FarmerPortalOtpChallenge
        {
            ChallengeTokenHash = otpHasher.Hash(rawToken), DestinationHash = destinationHash,
            OtpHash = otpHasher.Hash($"{rawToken}:{code}"), Purpose = purpose, PortalAccountId = accountId,
            InvitationId = invitationId, RequestIpHash = ipHash, MaxAttempts = MaxAttempts,
            CreatedAtUtc = now, ExpiresAtUtc = now + OtpLifetime
        });
        if (tenantId is Guid eventTenant && farmerId is Guid eventFarmer)
            db.FarmerPortalSecurityEvents.Add(new FarmerPortalSecurityEvent { TenantId = eventTenant, FarmerId = eventFarmer,
                PortalAccountId = accountId, EventType = "OtpRequested", Outcome = "Accepted", OccurredAtUtc = now });
        await db.SaveChangesAsync(ct);
        if (accountId is not null || invitationId is not null)
        {
            try { await sms.SendAsync(mobile, $"Your DairyFlow verification code is {code}. It expires in 5 minutes.", ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError("Farmer portal OTP delivery failed. Destination hash: {DestinationHash}", destinationHash);
            }
        }
        return new FarmerPortalOtpRequestResult(rawToken, GenericMessage);
    }

    public async Task<FarmerPortalAuthResult?> VerifyOtpAsync(VerifyFarmerPortalOtpRequest request,
        Guid? authenticatedSessionId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var challengeHash = otpHasher.Hash(request.ChallengeToken);
        var challenge = await db.FarmerPortalOtpChallenges.SingleOrDefaultAsync(x => x.ChallengeTokenHash == challengeHash, ct);
        if (challenge is null || challenge.ConsumedAtUtc is not null || challenge.InvalidatedAtUtc is not null
            || challenge.ExpiresAtUtc <= now || challenge.AttemptCount >= challenge.MaxAttempts) return null;
        if (!otpHasher.Verify($"{request.ChallengeToken}:{request.Code}", challenge.OtpHash))
        {
            challenge.AttemptCount++;
            if (challenge.AttemptCount >= challenge.MaxAttempts) challenge.InvalidatedAtUtc = now;
            await db.SaveChangesAsync(ct);
            return null;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        challenge.ConsumedAtUtc = now;
        ApplicationUser? identityUser = null;
        FarmerPortalAccount? account = null;
        if (challenge.Purpose == FarmerPortalOtpPurpose.AddMembership && authenticatedSessionId is null) return null;
        if (challenge.InvitationId is Guid invitationId)
        {
            var invitation = await db.FarmerPortalInvitations.IgnoreQueryFilters().SingleOrDefaultAsync(x =>
                x.Id == invitationId && x.ConsumedAtUtc == null && x.RevokedAtUtc == null && x.ExpiresAtUtc > now, ct);
            if (invitation is null) return null;
            var farmer = await db.Farmers.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == invitation.FarmerId
                && x.TenantId == invitation.TenantId && x.IsActive, ct);
            if (farmer is null || !otpHasher.Verify(NormalizeMobile(farmer.MobileNumber), challenge.DestinationHash)) return null;
            if (challenge.PortalAccountId is Guid linkedAccountId)
                account = await db.FarmerPortalAccounts.SingleOrDefaultAsync(x => x.Id == linkedAccountId && x.IsActive, ct);
            else
                account = await db.FarmerPortalAccounts.SingleOrDefaultAsync(x =>
                    x.NormalizedMobileNumber == NormalizeMobile(farmer.MobileNumber) && x.IsActive, ct);
            if (authenticatedSessionId is Guid addingSessionId)
            {
                var existingSession = await GetValidSessionAsync(addingSessionId, ct);
                if (existingSession is null || challenge.PortalAccountId != existingSession.PortalAccountId) return null;
                account = await db.FarmerPortalAccounts.SingleOrDefaultAsync(x => x.Id == existingSession.PortalAccountId && x.IsActive, ct);
                if (account is null) return null;
            }
            if (account is null)
            {
                identityUser = new ApplicationUser
                {
                    UserName = $"farmer-{Guid.NewGuid():N}", Email = $"farmer-{Guid.NewGuid():N}@portal.invalid",
                    FullName = farmer.FullName, PhoneNumber = NormalizeMobile(farmer.MobileNumber),
                    PhoneNumberConfirmed = true, TenantId = null, IsActive = true, CreatedAt = now
                };
                var createUser = await users.CreateAsync(identityUser);
                if (!createUser.Succeeded) return null;
                var addRole = await users.AddToRoleAsync(identityUser, DairyRoles.FarmerPortal);
                if (!addRole.Succeeded) throw new InvalidOperationException("The FarmerPortal role is not seeded.");
                account = new FarmerPortalAccount
                {
                    IdentityUserId = identityUser.Id, MobileNumber = NormalizeMobile(farmer.MobileNumber),
                    NormalizedMobileNumber = NormalizeMobile(farmer.MobileNumber), MobileVerifiedAtUtc = now,
                    CreatedAtUtc = now, UpdatedAtUtc = now
                };
                db.FarmerPortalAccounts.Add(account);
            }
            else identityUser = await users.FindByIdAsync(account.IdentityUserId);
            if (identityUser is not { IsActive: true } || !await users.IsInRoleAsync(identityUser, DairyRoles.FarmerPortal)) return null;

            using (writeScope.Enter(invitation.TenantId))
            {
                var existingMembership = await db.FarmerPortalMemberships.IgnoreQueryFilters().SingleOrDefaultAsync(x =>
                    x.TenantId == invitation.TenantId && x.FarmerId == invitation.FarmerId && x.PortalAccountId == account.Id, ct);
                if (existingMembership is null)
                {
                    var otherActive = await db.FarmerPortalMemberships.IgnoreQueryFilters().AnyAsync(x => x.TenantId == invitation.TenantId
                        && x.FarmerId == invitation.FarmerId && x.IsActive && x.Status == FarmerPortalMembershipStatus.Verified, ct);
                    if (otherActive) return null;
                    db.FarmerPortalMemberships.Add(new FarmerPortalMembership
                    {
                        TenantId = invitation.TenantId, FarmerId = invitation.FarmerId, PortalAccountId = account.Id,
                        InvitationId = invitation.Id, Status = FarmerPortalMembershipStatus.Verified, IsActive = true,
                        VerifiedMobileHash = challenge.DestinationHash, VerifiedAtUtc = now,
                        VerifiedBy = "mobile-otp"
                    });
                }
                else
                {
                    existingMembership.Status = FarmerPortalMembershipStatus.Verified;
                    existingMembership.IsActive = true; existingMembership.VerifiedAtUtc = now;
                    existingMembership.VerifiedBy = "mobile-otp"; existingMembership.VerifiedMobileHash = challenge.DestinationHash;
                }
                invitation.ConsumedAtUtc = now;
                db.FarmerPortalSecurityEvents.Add(new FarmerPortalSecurityEvent { TenantId = invitation.TenantId,
                    FarmerId = invitation.FarmerId, PortalAccountId = account.Id, EventType = "MembershipLinked", Outcome = "Verified",
                    ActorIdentityUserId = identityUser?.Id, OccurredAtUtc = now });
                await db.SaveChangesAsync(ct);
            }
        }
        else if (challenge.PortalAccountId is Guid existingId)
        {
            account = await db.FarmerPortalAccounts.SingleOrDefaultAsync(x => x.Id == existingId && x.IsActive, ct);
            if (account is null) return null;
            identityUser = await users.FindByIdAsync(account.IdentityUserId);
            if (identityUser is not { IsActive: true } || !await users.IsInRoleAsync(identityUser, DairyRoles.FarmerPortal)) return null;
        }
        else return null;

        if (account is null || identityUser is null || !identityUser.IsActive) return null;
        account.LastLoginAtUtc = now; account.UpdatedAtUtc = now;
        var memberships = await GetAccountMembershipsAsync(account.Id, ct);
        var selected = memberships.Count == 1 ? memberships[0].Id : (Guid?)null;
        var session = new FarmerPortalSession { PortalAccountId = account.Id, IdentityUserId = identityUser.Id,
            SelectedMembershipId = selected, CreatedAtUtc = now, ExpiresAtUtc = now.AddDays(14), LastSeenAtUtc = now };
        db.FarmerPortalSessions.Add(session);
        db.FarmerPortalSecurityEvents.Add(new FarmerPortalSecurityEvent { PortalAccountId = account.Id,
            EventType = "Login", Outcome = "Succeeded", ActorIdentityUserId = identityUser.Id, OccurredAtUtc = now });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new FarmerPortalAuthResult(account.Id, identityUser.Id, session.Id, memberships.Count > 1, memberships);
    }

    public async Task<FarmerPortalInvitationDetails> IssueInvitationAsync(FarmerPortalInvitationRequest request, CancellationToken ct)
    {
        var tenantId = tenantContext.TenantId ?? throw new UnauthorizedAccessException("An active dairy workspace is required.");
        var actor = tenantContext.UserId ?? throw new UnauthorizedAccessException();
        var farmer = await db.Farmers.SingleOrDefaultAsync(x => x.Id == request.FarmerId && x.TenantId == tenantId && x.IsActive, ct)
            ?? throw new KeyNotFoundException("Active farmer record was not found.");
        var raw = otpHasher.NewOpaqueToken(); var now = DateTimeOffset.UtcNow;
        var invitation = new FarmerPortalInvitation { TenantId = tenantId, FarmerId = farmer.Id,
            TokenHash = otpHasher.Hash(raw), CreatedBy = actor, CreatedAtUtc = now, ExpiresAtUtc = now.AddDays(7) };
        db.FarmerPortalInvitations.Add(invitation);
        await db.SaveChangesAsync(ct);
        return new FarmerPortalInvitationDetails(invitation.Id, farmer.Id, farmer.FarmerCode, farmer.FullName,
            invitation.ExpiresAtUtc, "Pending", raw);
    }

    public async Task<IReadOnlyList<FarmerPortalInvitationDetails>> GetInvitationsAsync(Guid? farmerId, CancellationToken ct)
    {
        var tenant = tenantContext.TenantId ?? throw new UnauthorizedAccessException();
        var query = from invitation in db.FarmerPortalInvitations.AsNoTracking()
                    join farmer in db.Farmers.AsNoTracking() on invitation.FarmerId equals farmer.Id
                    where invitation.TenantId == tenant && farmer.TenantId == tenant
                    select new { invitation, farmer };
        if (farmerId is Guid id) query = query.Where(x => x.farmer.Id == id);
        var rows = await query.OrderByDescending(x => x.invitation.CreatedAtUtc).Take(100).ToListAsync(ct);
        var now = DateTimeOffset.UtcNow;
        return rows.Select(x => new FarmerPortalInvitationDetails(x.invitation.Id, x.farmer.Id, x.farmer.FarmerCode,
            x.farmer.FullName, x.invitation.ExpiresAtUtc,
            x.invitation.ConsumedAtUtc is not null ? "Accepted" : x.invitation.RevokedAtUtc is not null ? "Revoked"
            : x.invitation.ExpiresAtUtc <= now ? "Expired" : "Pending")).ToArray();
    }

    public async Task<IReadOnlyList<FarmerPortalMembershipDetails>> GetMembershipsAsync(Guid sessionId, CancellationToken ct)
    {
        var session = await GetValidSessionAsync(sessionId, ct) ?? throw new UnauthorizedAccessException();
        return await GetAccountMembershipsAsync(session.PortalAccountId, ct);
    }

    public async Task SelectMembershipAsync(Guid sessionId, Guid membershipId, CancellationToken ct)
    {
        var session = await GetValidSessionAsync(sessionId, ct) ?? throw new UnauthorizedAccessException();
        var membership = await db.FarmerPortalMemberships.IgnoreQueryFilters().SingleOrDefaultAsync(x =>
            x.Id == membershipId && x.PortalAccountId == session.PortalAccountId && x.IsActive
            && x.Status == FarmerPortalMembershipStatus.Verified, ct);
        if (membership is null || !await db.Tenants.AnyAsync(x => x.Id == membership.TenantId && x.IsActive, ct)
            || !await db.Farmers.IgnoreQueryFilters().AnyAsync(x => x.Id == membership.FarmerId
                && x.TenantId == membership.TenantId && x.IsActive, ct))
            throw new UnauthorizedAccessException("That dairy membership is not available.");
        session.SelectedMembershipId = membershipId; session.LastSeenAtUtc = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task RevokeSessionAsync(Guid sessionId, CancellationToken ct)
    {
        var session = await GetValidSessionAsync(sessionId, ct) ?? throw new UnauthorizedAccessException();
        session.RevokedAtUtc = DateTimeOffset.UtcNow; session.RevocationReason = "UserLogout";
        await db.SaveChangesAsync(ct);
    }

    public async Task RevokeMembershipAsync(Guid membershipId, string reason, CancellationToken ct)
    {
        var tenant = tenantContext.TenantId ?? throw new UnauthorizedAccessException();
        var membership = await db.FarmerPortalMemberships.SingleOrDefaultAsync(x => x.Id == membershipId && x.TenantId == tenant, ct)
            ?? throw new KeyNotFoundException();
        membership.IsActive = false; membership.Status = FarmerPortalMembershipStatus.Revoked;
        membership.RevokedAtUtc = DateTimeOffset.UtcNow; membership.RevokedBy = tenantContext.UserId;
        membership.RevocationReason = reason.Trim();
        await db.FarmerPortalSecurityEvents.AddAsync(new FarmerPortalSecurityEvent { TenantId = tenant,
            FarmerId = membership.FarmerId, PortalAccountId = membership.PortalAccountId, EventType = "MembershipRevoked",
            Outcome = "Succeeded", ActorIdentityUserId = tenantContext.UserId, Details = reason.Trim(), OccurredAtUtc = DateTimeOffset.UtcNow }, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<FarmerPortalMembershipDetails>> GetMembershipsForCurrentAccountAsync(Guid sessionId, CancellationToken ct)
        => await GetMembershipsAsync(sessionId, ct);

    public async Task<FarmerPortalContextDetails> GetContextAsync(Guid sessionId, bool requireMembership, CancellationToken ct)
    {
        var session = await GetValidSessionAsync(sessionId, ct) ?? throw new UnauthorizedAccessException();
        Guid? tenantId = null; Guid? farmerId = null;
        if (session.SelectedMembershipId is Guid selected)
        {
            var membership = await db.FarmerPortalMemberships.IgnoreQueryFilters().SingleOrDefaultAsync(x =>
                x.Id == selected && x.PortalAccountId == session.PortalAccountId && x.IsActive
                && x.Status == FarmerPortalMembershipStatus.Verified, ct);
            if (membership is not null && await db.Tenants.AnyAsync(x => x.Id == membership.TenantId && x.IsActive, ct)
                && await db.Farmers.IgnoreQueryFilters().AnyAsync(x => x.Id == membership.FarmerId
                    && x.TenantId == membership.TenantId && x.IsActive, ct))
            { tenantId = membership.TenantId; farmerId = membership.FarmerId; }
            else
            {
                session.SelectedMembershipId = null;
                await db.SaveChangesAsync(ct);
            }
        }
        if (requireMembership && (!tenantId.HasValue || !farmerId.HasValue))
            throw new InvalidOperationException("Select an active dairy membership before opening this page.");
        return new FarmerPortalContextDetails(session.PortalAccountId, session.IdentityUserId, session.Id,
            session.SelectedMembershipId, tenantId, farmerId);
    }

    public async Task<bool> ValidateSessionAsync(Guid sessionId, string identityUserId, CancellationToken ct)
    {
        var session = await GetValidSessionAsync(sessionId, ct);
        return session is not null && session.IdentityUserId == identityUserId;
    }

    private Task<FarmerPortalSession?> GetValidSessionAsync(Guid id, CancellationToken ct) => db.FarmerPortalSessions
        .SingleOrDefaultAsync(x => x.Id == id && x.RevokedAtUtc == null && x.ExpiresAtUtc > DateTimeOffset.UtcNow, ct);

    private async Task<List<FarmerPortalMembershipDetails>> GetAccountMembershipsAsync(Guid accountId, CancellationToken ct)
    {
        var memberships = await db.FarmerPortalMemberships.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.PortalAccountId == accountId && x.IsActive && x.Status == FarmerPortalMembershipStatus.Verified)
            .Join(db.Tenants, m => m.TenantId, t => t.Id, (m, t) => new { m, t })
            .Join(db.Farmers.IgnoreQueryFilters(), x => new { x.m.FarmerId, x.m.TenantId }, f => new { FarmerId = f.Id, f.TenantId },
                (x, f) => new { x.m, x.t, f })
            .Where(x => x.t.IsActive && x.f.IsActive)
            .OrderBy(x => x.t.DairyName)
            .Select(x => new FarmerPortalMembershipDetails(x.m.Id, x.m.TenantId, x.t.DairyName,
                x.f.Id, x.f.FarmerCode, x.f.FullName, x.m.Status, x.m.IsActive, x.m.VerifiedAtUtc))
            .ToListAsync(ct);
        return memberships;
    }

    internal static string NormalizeMobile(string input)
    {
        var digits = new string(input.Where(char.IsDigit).ToArray());
        if (digits.StartsWith("91", StringComparison.Ordinal) && digits.Length == 12) digits = digits[2..];
        if (digits.Length is < 10 or > 13) throw new ArgumentException("Enter a valid mobile number.", nameof(input));
        return digits;
    }

    private const string GenericMessage = "If the number or invitation can be verified, a code will be sent.";
    private static FarmerPortalOtpRequestResult GenericRequestResult(string token) => new(token, GenericMessage);
}
