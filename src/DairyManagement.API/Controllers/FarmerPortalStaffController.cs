using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Route("api/v1/farmer-portal/staff"), Authorize(Roles = DairyRoles.Owner + "," + DairyRoles.Manager)]
[DairyManagement.Core.Security.SaasFeature("FARMER_PORTAL")]
public sealed class FarmerPortalStaffController(IFarmerPortalAuthenticationService authentication,
    IFarmerPortalSupportService support, ILivestockService livestock) : ControllerBase
{
    [HttpGet("invitations")]
    public Task<IReadOnlyList<FarmerPortalInvitationDetails>> Invitations([FromQuery] Guid? farmerId, CancellationToken ct)
        => authentication.GetInvitationsAsync(farmerId, ct);

    [HttpGet("animal-correction-requests")]
    public Task<IReadOnlyList<AnimalCorrectionRequestDetails>> AnimalCorrectionRequests([FromQuery] AnimalCorrectionRequestStatus? status, CancellationToken ct)
        => livestock.GetCorrectionRequestsAsync(status, ct);

    [HttpPost("animal-correction-requests/{id:guid}/review")]
    public async Task<IActionResult> ReviewAnimalCorrection(Guid id, AnimalCorrectionReviewRequest request, CancellationToken ct)
    { await livestock.ReviewCorrectionRequestAsync(id, request, ct); return NoContent(); }

    [HttpPost("invitations")]
    public async Task<ActionResult<FarmerPortalInvitationDetails>> IssueInvitation(FarmerPortalInvitationRequest request, CancellationToken ct)
        => Ok(await authentication.IssueInvitationAsync(request, ct));

    [HttpPost("memberships/{id:guid}/revoke")]
    public async Task<IActionResult> RevokeMembership(Guid id, RevokeFarmerPortalMembershipRequest request, CancellationToken ct)
    {
        await authentication.RevokeMembershipAsync(id, request.Reason, ct);
        return NoContent();
    }

    [HttpGet("support-tickets")]
    public Task<FarmerPortalPage<FarmerSupportTicketDetails>> Tickets([FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, [FromQuery] FarmerSupportTicketStatus? status = null, CancellationToken ct = default)
        => support.GetStaffTicketsAsync(page, pageSize, status, ct);

    [HttpGet("support-tickets/{id:guid}")]
    public async Task<ActionResult<FarmerSupportTicketDetails>> Ticket(Guid id, CancellationToken ct)
        => await support.GetStaffTicketAsync(id, ct) is { } item ? Ok(item) : NotFound();

    [HttpPost("support-tickets/{id:guid}/messages")]
    public async Task<ActionResult<FarmerSupportTicketDetails>> Reply(Guid id, FarmerPortalTicketStaffReplyRequest request, CancellationToken ct)
        => Ok(await support.AddStaffReplyAsync(id, request, ct));

    [HttpGet("mobile-change-approvals")]
    public Task<IReadOnlyList<FarmerPortalMobileChangeDetails>> PendingMobileChanges(CancellationToken ct)
        => support.GetPendingMobileChangesAsync(ct);

    [HttpPost("mobile-change-approvals")]
    [Authorize(Roles = DairyRoles.Owner)]
    public Task<FarmerPortalMobileChangeDetails> ReviewMobileChange(ReviewFarmerPortalMobileChangeRequest request, CancellationToken ct)
        => support.ReviewMobileChangeAsync(request, ct);
}
