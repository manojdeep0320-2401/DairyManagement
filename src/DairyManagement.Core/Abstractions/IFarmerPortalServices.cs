using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Abstractions;

public interface IFarmerPortalAuthenticationService
{
    Task<FarmerPortalOtpRequestResult> RequestOtpAsync(RequestFarmerPortalOtpRequest request,
        Guid? authenticatedSessionId, string? remoteIp, CancellationToken ct);
    Task<FarmerPortalAuthResult?> VerifyOtpAsync(VerifyFarmerPortalOtpRequest request,
        Guid? authenticatedSessionId, CancellationToken ct);
    Task<FarmerPortalInvitationDetails> IssueInvitationAsync(FarmerPortalInvitationRequest request, CancellationToken ct);
    Task<IReadOnlyList<FarmerPortalInvitationDetails>> GetInvitationsAsync(Guid? farmerId, CancellationToken ct);
    Task<IReadOnlyList<FarmerPortalMembershipDetails>> GetMembershipsAsync(Guid sessionId, CancellationToken ct);
    Task SelectMembershipAsync(Guid sessionId, Guid membershipId, CancellationToken ct);
    Task RevokeSessionAsync(Guid sessionId, CancellationToken ct);
    Task RevokeMembershipAsync(Guid membershipId, string reason, CancellationToken ct);
    Task<IReadOnlyList<FarmerPortalMembershipDetails>> GetMembershipsForCurrentAccountAsync(Guid sessionId, CancellationToken ct);
    Task<FarmerPortalContextDetails> GetContextAsync(Guid sessionId, bool requireMembership, CancellationToken ct);
    Task<bool> ValidateSessionAsync(Guid sessionId, string identityUserId, CancellationToken ct);
}

public interface IFarmerPortalQueryService
{
    Task<FarmerPortalMe> GetMeAsync(Guid sessionId, CancellationToken ct);
    Task<FarmerPortalDashboardSummary> GetDashboardAsync(Guid sessionId, CancellationToken ct);
    Task<FarmerPortalPage<FarmerPortalCollectionItem>> GetCollectionsAsync(Guid sessionId,
        FarmerPortalCollectionPageRequest request, CancellationToken ct);
    Task<FarmerPortalCollectionDetails?> GetCollectionAsync(Guid sessionId, Guid collectionId, CancellationToken ct);
    Task<FarmerPortalPage<FarmerPortalSettlementListItem>> GetSettlementsAsync(Guid sessionId, int page, int pageSize, CancellationToken ct);
    Task<FarmerPortalSettlementDetails?> GetSettlementAsync(Guid sessionId, Guid settlementId, CancellationToken ct);
    Task<FarmerPortalSettlementSlipDownload?> GetSettlementSlipAsync(Guid sessionId, Guid settlementId, string culture, CancellationToken ct);
    Task<FarmerPortalPage<FarmerPortalPaymentItem>> GetPaymentsAsync(Guid sessionId, int page, int pageSize, CancellationToken ct);
    Task<FarmerPortalPage<FarmerPortalAdvanceItem>> GetAdvancesAsync(Guid sessionId, int page, int pageSize, CancellationToken ct);
    Task<FarmerPortalCreditDetails> GetFeedCreditAsync(Guid sessionId, int page, int pageSize, CancellationToken ct);
    Task<FarmerPortalProfile> GetProfileAsync(Guid sessionId, CancellationToken ct);
}

public interface IFarmerPortalSupportService
{
    Task<FarmerPortalPage<FarmerPortalNotificationItem>> GetNotificationsAsync(Guid sessionId, int page, int pageSize, CancellationToken ct);
    Task MarkNotificationReadAsync(Guid sessionId, Guid notificationId, CancellationToken ct);
    Task UpdateNotificationPreferencesAsync(Guid sessionId, FarmerPortalNotificationPreferenceRequest request, CancellationToken ct);
    Task<FarmerPortalPage<FarmerSupportTicketDetails>> GetTicketsAsync(Guid sessionId, int page, int pageSize, CancellationToken ct);
    Task<FarmerPortalPage<FarmerSupportTicketDetails>> GetStaffTicketsAsync(int page, int pageSize,
        FarmerSupportTicketStatus? status, CancellationToken ct);
    Task<FarmerSupportTicketDetails?> GetStaffTicketAsync(Guid ticketId, CancellationToken ct);
    Task<FarmerSupportTicketDetails> CreateTicketAsync(Guid sessionId, FarmerSupportTicketRequest request, CancellationToken ct);
    Task<FarmerSupportTicketDetails?> GetTicketAsync(Guid sessionId, Guid ticketId, CancellationToken ct);
    Task<FarmerSupportTicketDetails> AddFarmerReplyAsync(Guid sessionId, Guid ticketId, FarmerSupportTicketMessageRequest request, CancellationToken ct);
    Task<FarmerSupportTicketDetails> AddStaffReplyAsync(Guid ticketId, FarmerPortalTicketStaffReplyRequest request, CancellationToken ct);
    Task<FarmerPortalMobileChangeDetails> RequestMobileChangeAsync(Guid sessionId, RequestFarmerPortalMobileChange request, CancellationToken ct);
    Task<FarmerPortalMobileChangeDetails?> CompleteMobileChangeOtpAsync(Guid sessionId,
        VerifyFarmerPortalMobileChangeOtpRequest request, CancellationToken ct);
    Task<FarmerPortalMobileChangeDetails> ReviewMobileChangeAsync(ReviewFarmerPortalMobileChangeRequest request, CancellationToken ct);
    Task<IReadOnlyList<FarmerPortalMobileChangeDetails>> GetPendingMobileChangesAsync(CancellationToken ct);
    Task SetPreferredCultureAsync(Guid sessionId, FarmerPortalCultureRequest request, CancellationToken ct);
}

public interface IFarmerPortalSmsProvider
{
    Task<bool> SendAsync(string destinationMobile, string message, CancellationToken ct);
}

public interface IFarmerPortalOtpHasher
{
    string Hash(string value);
    bool Verify(string value, string expectedHash);
    string NewCode();
    string NewOpaqueToken();
}

public interface IFarmerPortalSlipRenderer
{
    byte[] Render(FarmerSettlementDetails settlement, string dairyName, string farmerCode,
        decimal confirmedPaid, decimal pendingBank, decimal outstanding, DateTimeOffset generatedAtUtc, string culture);
}

public interface IFarmerPortalSlipStorage
{
    Task<string> StoreAsync(Guid tenantId, Guid artifactId, byte[] content, CancellationToken ct);
    Task<byte[]?> ReadAsync(string key, CancellationToken ct);
}

/// <summary>Short-lived, server-authorized tenant write scope used only after OTP/invitation validation.</summary>
public interface IFarmerPortalTenantWriteScope
{
    Guid? TenantId { get; }
    IDisposable Enter(Guid tenantId);
}
