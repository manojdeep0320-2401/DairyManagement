using System.Security.Cryptography;
using System.Text.Json;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Security;

public sealed partial class SecurityComplianceService
{
    private static readonly TimeSpan SupportRequestLifetime = TimeSpan.FromHours(24);
    private static readonly TimeSpan SupportSessionLifetime = TimeSpan.FromMinutes(30);

    public async Task<Guid> RequestPlatformSupportAccessAsync(CreatePlatformSupportAccessCommand command, CancellationToken ct)
    {
        if (!_tenant.IsPlatformAdmin) throw new UnauthorizedAccessException("Platform administrator access is required.");
        var actorId = RequireActorId();
        var tenant = await _db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.Id == command.TenantId && x.IsActive, ct)
            ?? throw new KeyNotFoundException("The active dairy tenant was not found.");
        var now = DateTimeOffset.UtcNow;
        var activeRequest = await _db.PlatformSupportAccessRequests.AnyAsync(x => x.TenantId == tenant.Id
            && (x.State == PlatformSupportAccessState.PendingApproval && x.ExpiresAtUtc > now
                || x.State == PlatformSupportAccessState.Approved && x.ExpiresAtUtc > now), ct);
        if (activeRequest) throw new InvalidOperationException("This dairy already has a pending or active platform support session.");
        var request = new PlatformSupportAccessRequest
        {
            TenantId = tenant.Id, RequestedByUserId = actorId, RequestReason = command.Reason.Trim(),
            RequestedAtUtc = now, ExpiresAtUtc = now.Add(SupportRequestLifetime), RowVersion = NewVersion()
        };
        _db.PlatformSupportAccessRequests.Add(request);
        AddAudit(tenant.Id, actorId, "Security", nameof(PlatformSupportAccessRequest), request.Id.ToString("N"),
            "SupportAccessRequested", JsonSerializer.Serialize(new { request.RequestReason, RequestExpiresAtUtc = request.ExpiresAtUtc }));
        await _db.SaveChangesAsync(ct);
        return request.Id;
    }

    public async Task<IReadOnlyList<PlatformSupportAccessRequestView>> GetPlatformSupportAccessRequestsAsync(
        bool pendingOnly, CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        await RequireActiveOwnerAsync(tenantId, ct);
        var query = from request in _db.PlatformSupportAccessRequests.AsNoTracking()
                    join tenant in _db.Tenants.AsNoTracking() on request.TenantId equals tenant.Id
                    where request.TenantId == tenantId
                    select new { request, tenant.DairyName, tenant.TenantCode };
        if (pendingOnly)
            query = query.Where(x => x.request.State == PlatformSupportAccessState.PendingApproval
                && x.request.ExpiresAtUtc > DateTimeOffset.UtcNow);
        return await query.OrderByDescending(x => x.request.RequestedAtUtc).Take(100)
            .Select(x => new PlatformSupportAccessRequestView(x.request.Id, x.request.TenantId,
                x.DairyName, x.TenantCode, x.request.RequestedByUserId, x.request.RequestReason,
                x.request.State, x.request.RequestedAtUtc, x.request.ExpiresAtUtc,
                x.request.DecidedByUserId, x.request.DecidedAtUtc, x.request.DecisionReason)).ToListAsync(ct);
    }

    public async Task ReviewPlatformSupportAccessAsync(Guid requestId, ReviewPlatformSupportAccessCommand command,
        CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var actor = await RequireActiveOwnerAsync(tenantId, ct);
        var request = await _db.PlatformSupportAccessRequests.SingleOrDefaultAsync(x => x.Id == requestId
            && x.TenantId == tenantId, ct) ?? throw new KeyNotFoundException("Support access request was not found.");
        if (request.State != PlatformSupportAccessState.PendingApproval)
            throw new InvalidOperationException("This support access request is no longer pending.");
        if (request.RequestedByUserId == actor.Id)
            throw new UnauthorizedAccessException("The requester cannot approve their own support access.");
        var now = DateTimeOffset.UtcNow;
        if (request.ExpiresAtUtc <= now)
        {
            request.State = PlatformSupportAccessState.Expired;
            request.DecidedByUserId = actor.Id;
            request.DecidedAtUtc = now;
            request.DecisionReason = "Request expired before review.";
            request.RowVersion = NewVersion();
            AddAudit(tenantId, actor.Id, "Security", nameof(PlatformSupportAccessRequest), request.Id.ToString("N"),
                "SupportAccessExpired", JsonSerializer.Serialize(new { request.RequestReason }));
            await _db.SaveChangesAsync(ct);
            throw new InvalidOperationException("This support access request has expired.");
        }
        request.State = command.Approve ? PlatformSupportAccessState.Approved : PlatformSupportAccessState.Rejected;
        request.DecidedByUserId = actor.Id;
        request.DecidedAtUtc = now;
        request.DecisionReason = command.Reason.Trim();
        request.ExpiresAtUtc = command.Approve ? now.Add(SupportSessionLifetime) : now;
        request.RowVersion = NewVersion();
        AddAudit(tenantId, actor.Id, "Security", nameof(PlatformSupportAccessRequest), request.Id.ToString("N"),
            command.Approve ? "SupportAccessApproved" : "SupportAccessRejected",
            JsonSerializer.Serialize(new { request.RequestedByUserId, request.ExpiresAtUtc, Reason = request.DecisionReason }));
        _db.SecurityEvents.Add(new SecurityEvent
        {
            TenantId = tenantId, ActorUserId = actor.Id, EventCode = "Security.SupportAccessReviewed",
            Outcome = command.Approve ? "Succeeded" : "Denied", Severity = SecuritySeverity.High,
            SubjectHash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(requestId.ToString("N"))))
        });
        await _db.SaveChangesAsync(ct);
    }

    public async Task RevokePlatformSupportAccessAsync(Guid requestId, RevokePlatformSupportAccessCommand command,
        CancellationToken ct)
    {
        var tenantId = RequireTenantId();
        var actor = await RequireActiveOwnerAsync(tenantId, ct);
        var request = await _db.PlatformSupportAccessRequests.SingleOrDefaultAsync(x => x.Id == requestId
            && x.TenantId == tenantId, ct) ?? throw new KeyNotFoundException("Support access request was not found.");
        if (request.State != PlatformSupportAccessState.Approved || request.ExpiresAtUtc <= DateTimeOffset.UtcNow)
            throw new InvalidOperationException("Only an active support session can be revoked.");
        request.State = PlatformSupportAccessState.Revoked;
        request.RowVersion = NewVersion();
        AddAudit(tenantId, actor.Id, "Security", nameof(PlatformSupportAccessRequest), request.Id.ToString("N"),
            "SupportAccessRevoked", JsonSerializer.Serialize(new { Reason = command.Reason.Trim() }));
        await _db.SaveChangesAsync(ct);
    }

    public async Task<PlatformSupportTenantSummary> GetPlatformSupportTenantSummaryAsync(Guid requestId,
        CancellationToken ct)
    {
        if (!_tenant.IsPlatformAdmin) throw new UnauthorizedAccessException("Platform administrator access is required.");
        var actorId = RequireActorId();
        var request = await _db.PlatformSupportAccessRequests.SingleOrDefaultAsync(x => x.Id == requestId, ct)
            ?? throw new KeyNotFoundException("Support access request was not found.");
        if (request.RequestedByUserId != actorId)
            throw new UnauthorizedAccessException("This support session belongs to a different platform administrator.");
        var now = DateTimeOffset.UtcNow;
        if (request.State != PlatformSupportAccessState.Approved)
            throw new UnauthorizedAccessException("The tenant Owner has not approved this support session.");
        if (request.ExpiresAtUtc <= now)
        {
            request.State = PlatformSupportAccessState.Expired;
            request.RowVersion = NewVersion();
            AddAudit(request.TenantId, actorId, "Security", nameof(PlatformSupportAccessRequest), request.Id.ToString("N"),
                "SupportAccessExpired", "{}");
            await _db.SaveChangesAsync(ct);
            throw new UnauthorizedAccessException("This read-only support session has expired.");
        }
        var tenant = await _db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.TenantId && x.IsActive, ct)
            ?? throw new UnauthorizedAccessException("The dairy tenant is inactive.");
        var startDate = DateOnly.FromDateTime(now.UtcDateTime).AddDays(-6);
        var farmerCount = await _db.Farmers.IgnoreQueryFilters().CountAsync(x => x.TenantId == request.TenantId, ct);
        var collectorCount = await _db.Collectors.IgnoreQueryFilters().CountAsync(x => x.TenantId == request.TenantId, ct);
        var recentCollections = await _db.MilkCollections.IgnoreQueryFilters().CountAsync(x => x.TenantId == request.TenantId
            && x.CollectionDate >= startDate, ct);
        AddAudit(request.TenantId, actorId, "Security", nameof(PlatformSupportAccessRequest), request.Id.ToString("N"),
            "SupportAccessSummaryRead", JsonSerializer.Serialize(new { Access = "ReadOnlySummary", farmerCount,
                collectorCount, recentCollections, request.ExpiresAtUtc }));
        _db.SecurityEvents.Add(new SecurityEvent
        {
            TenantId = request.TenantId, ActorUserId = actorId, EventCode = "Security.SupportAccessUsed",
            Outcome = "Succeeded", Severity = SecuritySeverity.Informational,
            SubjectHash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(request.Id.ToString("N"))))
        });
        await _db.SaveChangesAsync(ct);
        return new PlatformSupportTenantSummary(request.Id, request.TenantId, tenant.DairyName, tenant.TenantCode,
            farmerCount, collectorCount, recentCollections, request.ExpiresAtUtc);
    }
}
