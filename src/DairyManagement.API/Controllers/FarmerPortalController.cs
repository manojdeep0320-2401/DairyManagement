using System.Security.Claims;
using DairyManagement.API.Services;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.API.Controllers;

[ApiController, Route("api/v1/farmer-portal"), Authorize(Roles = DairyRoles.FarmerPortal)]
[DairyManagement.Core.Security.SaasFeature("FARMER_PORTAL")]
public sealed class FarmerPortalController(IFarmerPortalAuthenticationService authentication,
    IFarmerPortalQueryService queries, IFarmerPortalSupportService support, JwtTokenService tokens,
    ApplicationDbContext db, IFarmerLivestockPortalQueryService livestock) : ControllerBase
{
    [AllowAnonymous, EnableRateLimiting("farmer-portal-otp"), HttpPost("auth/request-otp")]
    public async Task<ActionResult<FarmerPortalOtpRequestResult>> RequestOtp(RequestFarmerPortalOtpRequest request, CancellationToken ct)
        => Ok(await authentication.RequestOtpAsync(request, ReadOptionalSessionId(), HttpContext.Connection.RemoteIpAddress?.ToString(), ct));

    [AllowAnonymous, EnableRateLimiting("farmer-portal-otp"), HttpPost("onboarding")]
    public async Task<ActionResult<FarmerPortalOtpRequestResult>> Onboarding(RequestFarmerPortalOtpRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.InvitationToken)) return BadRequest(new { message = "A dairy invitation is required to link a Farmer Master record." });
        return Ok(await authentication.RequestOtpAsync(request, ReadOptionalSessionId(), HttpContext.Connection.RemoteIpAddress?.ToString(), ct));
    }

    [AllowAnonymous, EnableRateLimiting("farmer-portal-otp"), HttpPost("auth/verify-otp")]
    public async Task<ActionResult<FarmerPortalTokenResponse>> VerifyOtp(VerifyFarmerPortalOtpRequest request, CancellationToken ct)
    {
        var result = await authentication.VerifyOtpAsync(request, ReadOptionalSessionId(), ct);
        if (result is null) return Unauthorized(new { message = "The code is invalid or expired. Request a new code." });
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == result.IdentityUserId && x.IsActive, ct);
        if (user is null) return Unauthorized();
        var token = await tokens.IssueFarmerPortalAsync(user, result.SessionId, ct);
        return Ok(new FarmerPortalTokenResponse(token.AccessToken, token.AccessTokenExpiresAt,
            token.RefreshToken, token.RefreshTokenExpiresAt, result));
    }

    [HttpPost("auth/logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var session = ReadSessionId(); await authentication.RevokeSessionAsync(session, ct);
        await db.RefreshTokens.Where(x => x.FarmerPortalSessionId == session && x.RevokedAt == null)
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.RevokedAt, DateTimeOffset.UtcNow), ct);
        return NoContent();
    }

    [HttpGet("me")] public Task<FarmerPortalMe> Me(CancellationToken ct) => queries.GetMeAsync(ReadSessionId(), ct);
    [HttpGet("memberships")] public Task<IReadOnlyList<FarmerPortalMembershipDetails>> Memberships(CancellationToken ct) => authentication.GetMembershipsAsync(ReadSessionId(), ct);

    [HttpPost("select-dairy")]
    public async Task<ActionResult<FarmerPortalTokenResponse>> SelectDairy(SelectFarmerPortalDairyRequest request, CancellationToken ct)
    {
        var session = ReadSessionId(); await authentication.SelectMembershipAsync(session, request.MembershipId, ct);
        var context = await authentication.GetContextAsync(session, true, ct);
        var user = await db.Users.SingleAsync(x => x.Id == context.IdentityUserId && x.IsActive, ct);
        var token = await tokens.IssueFarmerPortalAsync(user, session, ct);
        var memberships = await authentication.GetMembershipsAsync(session, ct);
        return Ok(new FarmerPortalTokenResponse(token.AccessToken, token.AccessTokenExpiresAt, token.RefreshToken,
            token.RefreshTokenExpiresAt, new FarmerPortalAuthResult(context.PortalAccountId, context.IdentityUserId, session, false, memberships)));
    }

    [HttpGet("dashboard")] public Task<FarmerPortalDashboardSummary> Dashboard(CancellationToken ct) => queries.GetDashboardAsync(ReadSessionId(), ct);
    [HttpGet("collections")] public Task<FarmerPortalPage<FarmerPortalCollectionItem>> Collections([FromQuery] FarmerPortalCollectionPageRequest request, CancellationToken ct) => queries.GetCollectionsAsync(ReadSessionId(), request, ct);
    [HttpGet("collections/{id:guid}")] public async Task<ActionResult<FarmerPortalCollectionDetails>> Collection(Guid id, CancellationToken ct) => await queries.GetCollectionAsync(ReadSessionId(), id, ct) is { } row ? Ok(row) : NotFound();

    [HttpGet("settlements")] public Task<FarmerPortalPage<FarmerPortalSettlementListItem>> Settlements([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) => queries.GetSettlementsAsync(ReadSessionId(), page, pageSize, ct);
    [HttpGet("settlements/{id:guid}")] public async Task<ActionResult<FarmerPortalSettlementDetails>> Settlement(Guid id, CancellationToken ct) => await queries.GetSettlementAsync(ReadSessionId(), id, ct) is { } row ? Ok(row) : NotFound();

    [HttpGet("settlements/{id:guid}/slip")]
    public async Task<IActionResult> SettlementSlip(Guid id, [FromQuery] string? culture, CancellationToken ct)
    {
        var slip = await queries.GetSettlementSlipAsync(ReadSessionId(), id, culture ?? "en-IN", ct);
        if (slip is null) return NotFound();
        Response.Headers.CacheControl = "no-store, private"; Response.Headers.Pragma = "no-cache";
        return File(slip.Content, slip.ContentType, slip.FileName);
    }

    [HttpGet("payments")] public Task<FarmerPortalPage<FarmerPortalPaymentItem>> Payments([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) => queries.GetPaymentsAsync(ReadSessionId(), page, pageSize, ct);
    [HttpGet("advances")] public Task<FarmerPortalPage<FarmerPortalAdvanceItem>> Advances([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) => queries.GetAdvancesAsync(ReadSessionId(), page, pageSize, ct);
    [HttpGet("feed-credit")] public Task<FarmerPortalCreditDetails> FeedCredit([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) => queries.GetFeedCreditAsync(ReadSessionId(), page, pageSize, ct);
    [HttpGet("notifications")] public Task<FarmerPortalPage<FarmerPortalNotificationItem>> Notifications([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) => support.GetNotificationsAsync(ReadSessionId(), page, pageSize, ct);

    [HttpPost("notifications/{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct) { await support.MarkNotificationReadAsync(ReadSessionId(), id, ct); return NoContent(); }
    [HttpPut("notification-preferences")]
    public async Task<IActionResult> NotificationPreferences(FarmerPortalNotificationPreferenceRequest request, CancellationToken ct) { await support.UpdateNotificationPreferencesAsync(ReadSessionId(), request, ct); return NoContent(); }

    [HttpGet("support-tickets")] public Task<FarmerPortalPage<FarmerSupportTicketDetails>> Tickets([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) => support.GetTicketsAsync(ReadSessionId(), page, pageSize, ct);
    [HttpPost("support-tickets")]
    public async Task<ActionResult<FarmerSupportTicketDetails>> CreateTicket(FarmerSupportTicketRequest request, CancellationToken ct)
    { var row = await support.CreateTicketAsync(ReadSessionId(), request, ct); return CreatedAtAction(nameof(Ticket), new { id = row.Id }, row); }
    [HttpGet("support-tickets/{id:guid}")] public async Task<ActionResult<FarmerSupportTicketDetails>> Ticket(Guid id, CancellationToken ct) => await support.GetTicketAsync(ReadSessionId(), id, ct) is { } row ? Ok(row) : NotFound();
    [HttpPost("support-tickets/{id:guid}/messages")] public async Task<ActionResult<FarmerSupportTicketDetails>> Reply(Guid id, FarmerSupportTicketMessageRequest request, CancellationToken ct) => Ok(await support.AddFarmerReplyAsync(ReadSessionId(), id, request, ct));

    [HttpGet("profile")] public Task<FarmerPortalProfile> Profile(CancellationToken ct) => queries.GetProfileAsync(ReadSessionId(), ct);
    [HttpGet("animals")] public Task<FarmerPortalAnimalsPage> Animals([FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => livestock.GetAnimalsAsync(ReadSessionId(), page, pageSize, ct);
    [HttpGet("animals/{id:guid}")] public async Task<ActionResult<FarmerPortalAnimalDetails>> Animal(Guid id, CancellationToken ct)
        => await livestock.GetAnimalAsync(ReadSessionId(), id, ct) is { } result ? Ok(result) : NotFound();
    [HttpPost("animal-correction-requests")] public async Task<IActionResult> SubmitAnimalCorrection(FarmerAnimalCorrectionRequest request, CancellationToken ct)
    { await livestock.SubmitCorrectionRequestAsync(ReadSessionId(), request, ct); return Accepted(new { message = "Correction request submitted for review. No source record was changed." }); }
    [HttpPost("animals/alerts/{id:guid}/read")] public async Task<IActionResult> MarkAnimalAlertRead(Guid id, CancellationToken ct)
    { await livestock.MarkAlertReadAsync(ReadSessionId(), id, ct); return NoContent(); }
    [HttpGet("animals/alert-preferences")] public Task<IReadOnlyList<AnimalHealthNotificationPreferenceDetails>> AnimalAlertPreferences(CancellationToken ct)
        => livestock.GetNotificationPreferencesAsync(ReadSessionId(), ct);
    [HttpPut("animals/alert-preferences")] public async Task<IActionResult> UpdateAnimalAlertPreference(AnimalHealthNotificationPreferenceRequest request, CancellationToken ct)
    { await livestock.UpdateNotificationPreferenceAsync(ReadSessionId(), request, ct); return NoContent(); }
    [HttpPut("profile/language")] public async Task<IActionResult> SetLanguage(FarmerPortalCultureRequest request, CancellationToken ct) { await support.SetPreferredCultureAsync(ReadSessionId(), request, ct); return NoContent(); }
    [HttpPost("profile/mobile-change")] public Task<FarmerPortalMobileChangeDetails> RequestMobileChange(RequestFarmerPortalMobileChange request, CancellationToken ct) => support.RequestMobileChangeAsync(ReadSessionId(), request, ct);
    [HttpPost("profile/mobile-change/verify")] public async Task<ActionResult<FarmerPortalMobileChangeDetails>> VerifyMobileChange(VerifyFarmerPortalMobileChangeOtpRequest request, CancellationToken ct) => await support.CompleteMobileChangeOtpAsync(ReadSessionId(), request, ct) is { } row ? Ok(row) : Unauthorized();

    private Guid ReadSessionId() => Guid.TryParse(User.FindFirstValue("portalSessionId"), out var session) ? session : throw new UnauthorizedAccessException();
    private Guid? ReadOptionalSessionId() => User.IsInRole(DairyRoles.FarmerPortal) && Guid.TryParse(User.FindFirstValue("portalSessionId"), out var session) ? session : null;
}
