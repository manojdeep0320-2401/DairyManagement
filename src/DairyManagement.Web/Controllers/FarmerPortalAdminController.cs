using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Web.Controllers;

[Authorize(Roles = DairyRoles.Owner + "," + DairyRoles.Manager)]
[DairyManagement.Core.Security.SaasFeature("FARMER_PORTAL")]
public sealed class FarmerPortalAdminController(IFarmerPortalAuthenticationService authentication,
    IFarmerPortalSupportService support, ApplicationDbContext db, ITenantContext tenantContext) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var tenantId = tenantContext.TenantId ?? throw new UnauthorizedAccessException();
        var invitations = await authentication.GetInvitationsAsync(null, ct);
        var tickets = await support.GetStaffTicketsAsync(1, 50, null, ct);
        var mobileChanges = await support.GetPendingMobileChangesAsync(ct);
        var farmers = await db.Farmers.AsNoTracking().Where(x => x.TenantId == tenantId && x.IsActive)
            .OrderBy(x => x.FarmerCode).Select(x => new FarmerPortalAdminFarmerOption(x.Id, x.FullName, x.FarmerCode)).ToListAsync(ct);
        var memberships = await (from membership in db.FarmerPortalMemberships.AsNoTracking()
            join farmer in db.Farmers.AsNoTracking() on new { FarmerId = membership.FarmerId, membership.TenantId }
                equals new { FarmerId = farmer.Id, farmer.TenantId }
            where membership.TenantId == tenantId
            orderby farmer.FarmerCode
            select new { membership.Id, farmer.FullName, farmer.FarmerCode, farmer.MobileNumber,
                membership.Status, membership.IsActive, membership.VerifiedAtUtc }).Take(200).ToListAsync(ct);
        var model = new FarmerPortalAdminIndexViewModel(invitations, tickets.Items, mobileChanges,
            memberships.Select(x => new FarmerPortalAdminMembershipItem(x.Id, x.FullName, x.FarmerCode,
                x.MobileNumber.Length <= 4 ? "****" : $"******{x.MobileNumber[^4..]}", x.Status, x.IsActive, x.VerifiedAtUtc)).ToArray(), farmers);
        ViewBag.InvitationLink = TempData["FarmerPortalInvitationLink"] as string;
        ViewBag.InvitationMessage = TempData["FarmerPortalInvitationMessage"] as string;
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Invite(Guid farmerId, CancellationToken ct)
    {
        var invitation = await authentication.IssueInvitationAsync(new FarmerPortalInvitationRequest(farmerId), ct);
        var link = Url.Action("Login", "FarmerPortal", new { invitation = invitation.InvitationToken }, Request.Scheme);
        TempData["FarmerPortalInvitationLink"] = link;
        TempData["FarmerPortalInvitationMessage"] = $"Invitation created for {invitation.FarmerName} ({invitation.FarmerCode}); expires {invitation.ExpiresAtUtc:g}. Copy and share the link using your normal channel.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RevokeMembership(Guid id, string reason, CancellationToken ct)
    {
        await authentication.RevokeMembershipAsync(id, reason, ct);
        TempData["Status"] = "Farmer portal membership revoked.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Ticket(Guid id, CancellationToken ct)
    {
        var ticket = await support.GetStaffTicketAsync(id, ct);
        return ticket is null ? NotFound() : View(ticket);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(Guid id, FarmerPortalStaffReplyViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            var row = await support.GetStaffTicketAsync(id, ct);
            if (row is null) return NotFound();
            ViewBag.ReplyModel = model;
            return View("Ticket", row);
        }
        await support.AddStaffReplyAsync(id, new FarmerPortalTicketStaffReplyRequest(model.Message,
            model.NewStatus, model.StatusReason), ct);
        TempData["Status"] = "Reply saved and farmer notified in their portal.";
        return RedirectToAction(nameof(Ticket), new { id });
    }

    [Authorize(Roles = DairyRoles.Owner), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewMobileChange(Guid requestId, bool approve, string reason, CancellationToken ct)
    {
        await support.ReviewMobileChangeAsync(new ReviewFarmerPortalMobileChangeRequest(requestId, approve, reason), ct);
        TempData["Status"] = approve ? "Mobile-change approval saved." : "Mobile-change request rejected.";
        return RedirectToAction(nameof(Index));
    }
}
