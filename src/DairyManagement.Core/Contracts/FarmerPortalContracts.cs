using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record RequestFarmerPortalOtpRequest(
    [StringLength(30)] string? MobileNumber,
    [StringLength(200)] string? InvitationToken,
    [StringLength(120)] string? ReturnTo);
public sealed record FarmerPortalOtpRequestResult(string ChallengeToken, string Message);
public sealed record VerifyFarmerPortalOtpRequest([Required, StringLength(128)] string ChallengeToken,
    [Required, RegularExpression("^[0-9]{6}$")] string Code);
public sealed record FarmerPortalAuthResult(Guid PortalAccountId, string IdentityUserId, Guid SessionId,
    bool RequiresDairySelection, IReadOnlyList<FarmerPortalMembershipDetails> Memberships);
public sealed record FarmerPortalTokenResponse(string AccessToken, DateTimeOffset AccessExpiresAtUtc,
    string RefreshToken, DateTimeOffset RefreshExpiresAtUtc, FarmerPortalAuthResult Portal);
public sealed record SelectFarmerPortalDairyRequest([Required] Guid MembershipId);
public sealed record FarmerPortalInvitationRequest([Required] Guid FarmerId);
public sealed record RevokeFarmerPortalMembershipRequest([Required, StringLength(500, MinimumLength = 5)] string Reason);
public sealed record FarmerPortalInvitationDetails(Guid Id, Guid FarmerId, string FarmerCode, string FarmerName,
    DateTimeOffset ExpiresAtUtc, string Status, string? InvitationToken = null);
public sealed record FarmerPortalMembershipDetails(Guid Id, Guid TenantId, string DairyName,
    Guid FarmerId, string FarmerCode, string FarmerName, FarmerPortalMembershipStatus Status, bool IsActive,
    DateTimeOffset? VerifiedAtUtc);
public sealed record FarmerPortalMe(Guid PortalAccountId, string FullName, string MobileMasked,
    string PreferredCulture, IReadOnlyList<FarmerPortalMembershipDetails> Memberships,
    Guid? SelectedMembershipId, string? SelectedDairyName, string? FarmerCode);
public sealed record FarmerPortalProfile(string FullName, string FarmerCode, string MobileMasked,
    string? Address, string? Village, string? District, string? State, string? Pincode,
    IReadOnlyList<string> DairyNames, string? MaskedBankAccount, string? BankName,
    string PreferredCulture, DateTimeOffset? MobileVerifiedAtUtc);
public sealed record FarmerPortalCultureRequest([Required, RegularExpression("^(en-IN|hi-IN|gu-IN)$")] string Culture);
public sealed record RequestFarmerPortalMobileChange([Required, Phone] string NewMobileNumber, bool OldNumberUnavailable = false);
public sealed record FarmerPortalMobileChangeDetails(Guid Id, FarmerPortalMobileChangeStatus Status,
    string MaskedCurrentMobile, string MaskedNewMobile, int PendingDairyApprovals,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? AppliedAtUtc, string? ChallengeToken = null);
public sealed record VerifyFarmerPortalMobileChangeOtpRequest([Required] Guid RequestId,
    [Required, StringLength(128)] string ChallengeToken, [Required, RegularExpression("^[0-9]{6}$")] string Code);
public sealed record ReviewFarmerPortalMobileChangeRequest([Required] Guid RequestId,
    bool Approve, [Required, StringLength(500, MinimumLength = 5)] string Reason);

public sealed record FarmerPortalCollectionItem(Guid Id, DateOnly CollectionDate, ShiftType ShiftType,
    MilkType MilkType, decimal QuantityLitres, decimal FatPercentage, decimal SNFPercentage,
    decimal? RatePerLitre, decimal? TotalAmount, MilkPricingStatus PricingStatus,
    MilkCollectionStatus CollectionStatus, decimal AcceptedQuantityLitres, decimal RejectedQuantityLitres,
    decimal HeldQuantityLitres, string? CollectorName, DateTimeOffset CreatedAtUtc);
public sealed record FarmerPortalPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
public sealed record FarmerPortalCollectionPageRequest(DateOnly? From, DateOnly? To, MilkType? MilkType,
    MilkCollectionStatus? Status, int Page = 1, int PageSize = 20);
public sealed record FarmerPortalQualityAttempt(int AttemptNumber, MilkQualityAssessmentStatus Status,
    decimal? FatPercentage, decimal? SNFPercentage, DateTimeOffset TestedAtUtc);
public sealed record FarmerPortalQualityHistory(MilkQualityDecisionStatus Status, decimal AcceptedLitres,
    decimal RejectedLitres, decimal HeldLitres, string Reason, DateTimeOffset DecidedAtUtc);
public sealed record FarmerPortalCorrectionHistory(MilkCollectionCorrectionStatus Status, string Reason,
    DateTimeOffset RequestedAtUtc, DateTimeOffset? ReviewedAtUtc);
public sealed record FarmerPortalCollectionDetails(FarmerPortalCollectionItem Collection,
    bool QualityTestingRequired, IReadOnlyList<FarmerPortalQualityAttempt> QualityAttempts,
    IReadOnlyList<FarmerPortalQualityHistory> QualityHistory,
    IReadOnlyList<FarmerPortalCorrectionHistory> CorrectionHistory);
public sealed record FarmerPortalSettlementListItem(Guid Id, DateOnly CycleStartDate, DateOnly CycleEndDate,
    FarmerSettlementStatus Status, decimal GrossMilkAmount, decimal AdvanceRecoveryAmount,
    decimal FeedCreditRecoveryAmount, decimal ApprovedAddendumAmount, decimal NetPayable,
    decimal ConfirmedPaid, decimal PendingBankPayment, decimal Outstanding);
public sealed record FarmerPortalSettlementLine(Guid MilkCollectionId, DateOnly CollectionDate, ShiftType ShiftType,
    MilkType MilkType, decimal QuantityLitres, decimal FatPercentage, decimal SNFPercentage,
    decimal RatePerLitre, decimal Amount, decimal RejectedLitres, decimal HeldLitres);
public sealed record FarmerPortalSettlementDetails(FarmerPortalSettlementListItem Settlement,
    IReadOnlyList<FarmerPortalSettlementLine> Collections, IReadOnlyList<FarmerPortalPaymentItem> Payments,
    DateTimeOffset? FinalizedAtUtc);
public sealed record FarmerPortalPaymentItem(Guid Id, Guid? SettlementId, DateOnly PaymentDate,
    decimal Amount, decimal ReversedAmount, decimal NetAmount, FarmerPaymentMethod Method,
    FarmerPaymentStatus Status, string? Reference, DateTimeOffset CreatedAtUtc, bool IsBankConfirmed);
public sealed record FarmerPortalAdvanceItem(Guid Id, string AdvanceNumber, string Type,
    DateOnly RequestDate, decimal ApprovedAmount, decimal ConfirmedDisbursedAmount,
    decimal RecoveredAmount, decimal OutstandingAmount, FarmerAdvanceStatus Status);
public sealed record FarmerPortalCreditItem(Guid SaleId, string InvoiceNumber, DateOnly SaleDate,
    decimal OriginalCredit, decimal OutstandingAmount);
public sealed record FarmerPortalCreditDetails(decimal OutstandingAmount,
    IReadOnlyList<FarmerPortalCreditItem> Invoices,
    IReadOnlyList<FarmerCreditTransactionDetails> Transactions,
    IReadOnlyList<FarmerCreditRecoveryDetails> Recoveries);
public sealed record FarmerPortalNotificationItem(Guid Id, FarmerPortalNotificationType Type,
    string Title, string Message, DateTimeOffset CreatedAtUtc, DateTimeOffset? ReadAtUtc);
public sealed record FarmerPortalNotificationPreferenceRequest(
    IReadOnlyDictionary<FarmerPortalNotificationType, bool> InAppEnabled);
public sealed record FarmerSupportTicketRequest(
    [Required] FarmerSupportTicketType Type,
    [Required, StringLength(160, MinimumLength = 4)] string Subject,
    [Required, StringLength(4000, MinimumLength = 10)] string Description,
    [StringLength(40)] string? RelatedRecordType,
    Guid? RelatedRecordId);
public sealed record FarmerSupportTicketMessageRequest([Required, StringLength(4000, MinimumLength = 2)] string Message);
public sealed record FarmerSupportTicketMessageDetails(Guid Id, FarmerSupportAuthorType AuthorType,
    string AuthorName, string Message, DateTimeOffset CreatedAtUtc);
public sealed record FarmerSupportTicketStatusHistoryDetails(FarmerSupportTicketStatus? OldStatus,
    FarmerSupportTicketStatus NewStatus, string ChangedBy, string? Reason, DateTimeOffset ChangedAtUtc);
public sealed record FarmerSupportTicketDetails(Guid Id, string TicketNumber, FarmerSupportTicketType Type,
    FarmerSupportTicketStatus Status, string Subject, string Description,
    string? RelatedRecordType, Guid? RelatedRecordId, DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc, IReadOnlyList<FarmerSupportTicketMessageDetails> Messages,
    IReadOnlyList<FarmerSupportTicketStatusHistoryDetails> History);
public sealed record FarmerPortalDashboardSummary(string DairyName, string FarmerCode, string FarmerName,
    DateOnly CycleStartDate, DateOnly CycleEndDate, decimal TotalCollectedLitres,
    decimal AcceptedLitres, decimal PendingQualityLitres, decimal HeldLitres, decimal RejectedLitres,
    int PendingPricingCount, decimal EstimatedPayableAmount, decimal FinalizedSettlementAmount,
    decimal ConfirmedPaidAmount, decimal PendingBankPaymentAmount, decimal OutstandingPaymentAmount,
    decimal AdvanceBalance, decimal FeedMedicineCreditBalance,
    IReadOnlyList<FarmerPortalCollectionItem> RecentCollections,
    IReadOnlyList<FarmerPortalNotificationItem> RecentNotifications, DateTimeOffset LastUpdatedAtUtc);
public sealed record FarmerPortalSettlementSlipDownload(string FileName, string ContentType, byte[] Content);
public sealed record FarmerPortalContextDetails(Guid PortalAccountId, string IdentityUserId,
    Guid SessionId, Guid? MembershipId, Guid? TenantId, Guid? FarmerId);

public sealed record FarmerPortalTicketStaffReplyRequest(
    [Required, StringLength(4000, MinimumLength = 2)] string Message,
    FarmerSupportTicketStatus? NewStatus,
    [StringLength(500)] string? StatusReason);
