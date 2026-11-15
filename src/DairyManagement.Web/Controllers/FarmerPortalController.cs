using System.Security.Claims;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Web.Controllers;

[Authorize(AuthenticationSchemes = FarmerPortalCookieDefaults.Scheme)]
[DairyManagement.Core.Security.SaasFeature("FARMER_PORTAL")]
public sealed class FarmerPortalController(IFarmerPortalAuthenticationService authentication,
    IFarmerPortalQueryService queries, IFarmerPortalSupportService support,
    IFarmerLivestockPortalQueryService livestock,
    UserManager<ApplicationUser> users, ApplicationDbContext db) : Controller
{
    [AllowAnonymous, HttpGet]
    public IActionResult Login([FromQuery] string? invitation = null)
        => View(new FarmerPortalLoginViewModel { InvitationToken = invitation });

    [AllowAnonymous, EnableRateLimiting("farmer-portal-otp"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestOtp(FarmerPortalLoginViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid || (string.IsNullOrWhiteSpace(model.InvitationToken) && string.IsNullOrWhiteSpace(model.MobileNumber)))
        {
            ModelState.AddModelError(string.Empty, "Enter your mobile number or use your dairy invitation link.");
            return View("Login", model);
        }
        try
        {
            var result = await authentication.RequestOtpAsync(new RequestFarmerPortalOtpRequest(model.MobileNumber,
                model.InvitationToken, null), null, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
            TempData["OtpStatus"] = result.Message;
            return View("VerifyOtp", new FarmerPortalOtpViewModel { ChallengeToken = result.ChallengeToken });
        }
        catch (ArgumentException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View("Login", model);
        }
    }

    [AllowAnonymous, EnableRateLimiting("farmer-portal-otp"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyOtp(FarmerPortalOtpViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        var result = await authentication.VerifyOtpAsync(new VerifyFarmerPortalOtpRequest(model.ChallengeToken, model.Code), null, ct);
        if (result is null)
        {
            ModelState.AddModelError(string.Empty, "The code is invalid or expired. Request a new code.");
            return View(model);
        }
        await SignInPortalAsync(result, ct);
        return result.RequiresDairySelection || result.Memberships.Count == 0
            ? RedirectToAction(nameof(SelectDairy)) : RedirectToAction(nameof(Dashboard));
    }

    [HttpGet]
    public async Task<IActionResult> SelectDairy(CancellationToken ct)
    {
        var memberships = await authentication.GetMembershipsAsync(ReadSessionId(), ct);
        return View(memberships);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SelectDairy(SelectFarmerPortalDairyRequest model, CancellationToken ct)
    {
        try
        {
            await authentication.SelectMembershipAsync(ReadSessionId(), model.MembershipId, ct);
            var context = await authentication.GetContextAsync(ReadSessionId(), true, ct);
            _ = await users.FindByIdAsync(context.IdentityUserId) ?? throw new UnauthorizedAccessException();
            var memberships = await authentication.GetMembershipsAsync(ReadSessionId(), ct);
            await SignInPortalAsync(new FarmerPortalAuthResult(context.PortalAccountId, context.IdentityUserId,
                context.SessionId, false, memberships), ct);
            return RedirectToAction(nameof(Dashboard));
        }
        catch (UnauthorizedAccessException)
        {
            ModelState.AddModelError(string.Empty, "That dairy membership is not available.");
            return View(await authentication.GetMembershipsAsync(ReadSessionId(), ct));
        }
    }

    [HttpGet]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        try { return View(await queries.GetDashboardAsync(ReadSessionId(), ct)); }
        catch (InvalidOperationException) { return RedirectToAction(nameof(SelectDairy)); }
    }

    [HttpGet]
    public async Task<IActionResult> Animals(int page = 1, CancellationToken ct = default)
    {
        try { var session = ReadSessionId(); ViewBag.HealthPreferences = await livestock.GetNotificationPreferencesAsync(session, ct); return View(await livestock.GetAnimalsAsync(session, page, 25, ct)); }
        catch (InvalidOperationException) { return RedirectToAction(nameof(SelectDairy)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAnimalAlertRead(Guid id, CancellationToken ct)
    { try { await livestock.MarkAlertReadAsync(ReadSessionId(), id, ct); } catch (InvalidOperationException) { return RedirectToAction(nameof(SelectDairy)); } catch (UnauthorizedAccessException) { return Forbid(); } return RedirectToAction(nameof(Animals)); }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateAnimalAlertPreference(AnimalHealthNotificationPreferenceRequest request, CancellationToken ct)
    { try { await livestock.UpdateNotificationPreferenceAsync(ReadSessionId(), request, ct); TempData["LivestockStatus"] = "Animal health notification preference saved."; } catch (InvalidOperationException) { return RedirectToAction(nameof(SelectDairy)); } catch (Exception ex) when (ex is ArgumentException or UnauthorizedAccessException) { TempData["LivestockError"] = ex.Message; } return RedirectToAction(nameof(Animals)); }

    [HttpGet]
    public async Task<IActionResult> Animal(Guid id, CancellationToken ct)
    {
        try { var result = await livestock.GetAnimalAsync(ReadSessionId(), id, ct); return result is null ? NotFound() : View(result); }
        catch (InvalidOperationException) { return RedirectToAction(nameof(SelectDairy)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitAnimalCorrection(FarmerAnimalCorrectionRequestViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) { TempData["LivestockError"] = "Enter a correction request of at least five characters."; return RedirectToAction(nameof(Animal), new { id = model.AnimalId }); }
        try
        {
            await livestock.SubmitCorrectionRequestAsync(ReadSessionId(), new FarmerAnimalCorrectionRequest(
                model.AnimalId, model.TargetType, model.TargetRecordId, model.RequestText, model.IdempotencyKey), ct);
            TempData["LivestockStatus"] = "Your correction request was sent to the dairy for review. The animal record was not changed.";
        }
        catch (ArgumentException ex) { TempData["LivestockError"] = ex.Message; }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Animal), new { id = model.AnimalId });
    }

    [HttpGet]
    public async Task<IActionResult> Collections([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] DairyManagement.Core.Entities.MilkType? milkType, [FromQuery] int page = 1, CancellationToken ct = default)
    {
        var filter = new FarmerPortalCollectionPageRequest(from, to, milkType, null, page, 20);
        ViewBag.From = from?.ToString("yyyy-MM-dd"); ViewBag.To = to?.ToString("yyyy-MM-dd"); ViewBag.MilkType = milkType;
        return View(await queries.GetCollectionsAsync(ReadSessionId(), filter, ct));
    }

    [HttpGet]
    public async Task<IActionResult> Collection(Guid id, CancellationToken ct)
    {
        var row = await queries.GetCollectionAsync(ReadSessionId(), id, ct);
        return row is null ? NotFound() : View(row);
    }

    [HttpGet]
    public async Task<IActionResult> Settlements([FromQuery] int page = 1, CancellationToken ct = default)
        => View(await queries.GetSettlementsAsync(ReadSessionId(), page, 20, ct));

    [HttpGet]
    public async Task<IActionResult> Settlement(Guid id, CancellationToken ct)
    {
        var row = await queries.GetSettlementAsync(ReadSessionId(), id, ct);
        return row is null ? NotFound() : View(row);
    }

    [HttpGet]
    public async Task<IActionResult> Slip(Guid id, [FromQuery] string? culture, CancellationToken ct)
    {
        var slip = await queries.GetSettlementSlipAsync(ReadSessionId(), id, culture ?? "en-IN", ct);
        if (slip is null) return NotFound();
        Response.Headers.CacheControl = "no-store, private"; Response.Headers.Pragma = "no-cache";
        return File(slip.Content, slip.ContentType, slip.FileName);
    }

    [HttpGet]
    public async Task<IActionResult> Payments([FromQuery] int page = 1, CancellationToken ct = default)
        => View(await queries.GetPaymentsAsync(ReadSessionId(), page, 20, ct));

    [HttpGet]
    public async Task<IActionResult> Advances([FromQuery] int page = 1, CancellationToken ct = default)
        => View(await queries.GetAdvancesAsync(ReadSessionId(), page, 20, ct));

    [HttpGet]
    public async Task<IActionResult> FeedCredit([FromQuery] int page = 1, CancellationToken ct = default)
        => View(await queries.GetFeedCreditAsync(ReadSessionId(), page, 20, ct));

    [HttpGet]
    public async Task<IActionResult> Notifications([FromQuery] int page = 1, CancellationToken ct = default)
        => View(await support.GetNotificationsAsync(ReadSessionId(), page, 20, ct));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkNotificationRead(Guid id, CancellationToken ct)
    { await support.MarkNotificationReadAsync(ReadSessionId(), id, ct); return RedirectToAction(nameof(Notifications)); }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveNotificationPreferences(FarmerPortalNotificationPreferenceRequest model, CancellationToken ct)
    { await support.UpdateNotificationPreferencesAsync(ReadSessionId(), model, ct); TempData["Status"] = "Notification preferences updated."; return RedirectToAction(nameof(Notifications)); }

    [HttpGet]
    public async Task<IActionResult> Tickets([FromQuery] int page = 1, CancellationToken ct = default)
        => View(await support.GetTicketsAsync(ReadSessionId(), page, 20, ct));

    [HttpGet]
    public IActionResult NewTicket() => View(new FarmerSupportTicketRequest(DairyManagement.Core.Entities.FarmerSupportTicketType.GeneralSupport, "", "", null, null));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> NewTicket(FarmerSupportTicketRequest model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        try { var ticket = await support.CreateTicketAsync(ReadSessionId(), model, ct); return RedirectToAction(nameof(Ticket), new { id = ticket.Id }); }
        catch (Exception ex) when (ex is ArgumentException or UnauthorizedAccessException)
        { ModelState.AddModelError(string.Empty, ex.Message); return View(model); }
    }

    [HttpGet]
    public async Task<IActionResult> Ticket(Guid id, CancellationToken ct)
    {
        var row = await support.GetTicketAsync(ReadSessionId(), id, ct);
        return row is null ? NotFound() : View(row);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(Guid id, FarmerSupportTicketMessageRequest model, CancellationToken ct)
    { await support.AddFarmerReplyAsync(ReadSessionId(), id, model, ct); return RedirectToAction(nameof(Ticket), new { id }); }

    [HttpGet]
    public async Task<IActionResult> Profile(CancellationToken ct)
    {
        ViewBag.Me = await queries.GetMeAsync(ReadSessionId(), ct);
        return View(await queries.GetProfileAsync(ReadSessionId(), ct));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetLanguage(FarmerPortalCultureRequest model, CancellationToken ct)
    {
        await support.SetPreferredCultureAsync(ReadSessionId(), model, ct);
        TempData["Status"] = "Language preference saved.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestMobileChange(FarmerPortalMobileChangeViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return RedirectToAction(nameof(Profile));
        try
        {
            var result = await support.RequestMobileChangeAsync(ReadSessionId(),
                new RequestFarmerPortalMobileChange(model.NewMobileNumber, model.OldNumberUnavailable), ct);
            return View("VerifyMobileChange", new FarmerPortalMobileChangeViewModel { RequestId = result.Id,
                ChallengeToken = result.ChallengeToken ?? "", NewMobileNumber = model.NewMobileNumber });
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        { TempData["Error"] = ex.Message; return RedirectToAction(nameof(Profile)); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyMobileChange(FarmerPortalMobileChangeViewModel model, CancellationToken ct)
    {
        var result = await support.CompleteMobileChangeOtpAsync(ReadSessionId(),
            new VerifyFarmerPortalMobileChangeOtpRequest(model.RequestId, model.ChallengeToken, model.Code), ct);
        if (result is null)
        {
            ModelState.AddModelError(string.Empty, "The verification code is invalid or expired.");
            return View(model);
        }
        if (result.ChallengeToken is not null)
            return View(new FarmerPortalMobileChangeViewModel { RequestId = result.Id, ChallengeToken = result.ChallengeToken,
                NewMobileNumber = model.NewMobileNumber });
        TempData["Status"] = "New mobile verified. Your dairies must approve the change before Farmer Master records update.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var session = ReadSessionId();
        try { await authentication.RevokeSessionAsync(session, ct); }
        catch (UnauthorizedAccessException) { }
        await HttpContext.SignOutAsync(FarmerPortalCookieDefaults.Scheme);
        return RedirectToAction(nameof(Login));
    }

    private Guid ReadSessionId()
        => Guid.TryParse(User.FindFirstValue("portalSessionId"), out var value) ? value : throw new UnauthorizedAccessException();

    private async Task SignInPortalAsync(FarmerPortalAuthResult result, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(result.SessionId, false, ct);
        var user = await users.FindByIdAsync(context.IdentityUserId) ?? throw new UnauthorizedAccessException();
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id), new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, DairyRoles.FarmerPortal), new("portalSessionId", result.SessionId.ToString()),
            new("portalAccountId", context.PortalAccountId.ToString()), new("farmerculture",
                await db.FarmerPortalAccounts.Where(x => x.Id == context.PortalAccountId).Select(x => x.PreferredCulture).SingleAsync(ct))
        };
        if (context.MembershipId is Guid membership) claims.Add(new Claim("membershipid", membership.ToString()));
        if (context.TenantId is Guid tenant) claims.Add(new Claim("tenantid", tenant.ToString()));
        if (context.FarmerId is Guid farmer) claims.Add(new Claim("farmerid", farmer.ToString()));
        var identity = new ClaimsIdentity(claims, FarmerPortalCookieDefaults.Scheme, ClaimTypes.Name, ClaimTypes.Role);
        await HttpContext.SignInAsync(FarmerPortalCookieDefaults.Scheme, new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true, AllowRefresh = true, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(12) });
    }
}
