using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Web.ViewModels;

public sealed class FarmerPortalLoginViewModel
{
    [Phone, StringLength(30)] public string? MobileNumber { get; set; }
    [StringLength(200)] public string? InvitationToken { get; set; }
}

public sealed class FarmerPortalOtpViewModel
{
    [Required, StringLength(128)] public string ChallengeToken { get; set; } = "";
    [Required, RegularExpression("^[0-9]{6}$")] public string Code { get; set; } = "";
}

public sealed class FarmerPortalMobileChangeViewModel
{
    [Required, Phone] public string NewMobileNumber { get; set; } = "";
    public bool OldNumberUnavailable { get; set; }
    public Guid RequestId { get; set; }
    [Required, StringLength(128)] public string ChallengeToken { get; set; } = "";
    [Required, RegularExpression("^[0-9]{6}$")] public string Code { get; set; } = "";
}

public sealed record FarmerPortalAdminMembershipItem(Guid Id, string FarmerName, string FarmerCode,
    string MaskedMobile, FarmerPortalMembershipStatus Status, bool IsActive, DateTimeOffset? VerifiedAtUtc);

public sealed record FarmerPortalAdminFarmerOption(Guid Id, string FarmerName, string FarmerCode);

public sealed record FarmerPortalAdminIndexViewModel(
    IReadOnlyList<FarmerPortalInvitationDetails> Invitations,
    IReadOnlyList<FarmerSupportTicketDetails> Tickets,
    IReadOnlyList<FarmerPortalMobileChangeDetails> PendingMobileChanges,
    IReadOnlyList<FarmerPortalAdminMembershipItem> Memberships,
    IReadOnlyList<FarmerPortalAdminFarmerOption> Farmers);

public sealed class FarmerPortalStaffReplyViewModel
{
    [Required, StringLength(4000, MinimumLength = 2)] public string Message { get; set; } = "";
    public FarmerSupportTicketStatus? NewStatus { get; set; }
    [StringLength(500)] public string? StatusReason { get; set; }
}

public sealed class FarmerAnimalCorrectionRequestViewModel
{
    [Required] public Guid AnimalId { get; set; }
    [Required] public AnimalCorrectionTargetType TargetType { get; set; }
    public Guid? TargetRecordId { get; set; }
    [Required, StringLength(2000, MinimumLength = 5)] public string RequestText { get; set; } = "";
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
}
