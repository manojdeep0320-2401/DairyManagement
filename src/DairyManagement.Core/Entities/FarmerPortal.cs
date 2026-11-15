namespace DairyManagement.Core.Entities;

public enum FarmerPortalMembershipStatus { Pending = 1, Verified = 2, Rejected = 3, Revoked = 4 }
public enum FarmerPortalOtpPurpose { Login = 1, Enroll = 2, AddMembership = 3, ChangeMobileOld = 4, ChangeMobileNew = 5, Recover = 6 }
public enum FarmerPortalNotificationType { CollectionRecorded = 1, CollectionCorrected = 2, QualityUpdated = 3, SettlementFinalized = 4, PaymentConfirmed = 5, AdvanceRecoveryPosted = 6, FeedCreditRecoveryPosted = 7, SupportTicketUpdated = 8, LivestockHealthAlert = 9 }
public enum FarmerSupportTicketType { CollectionIssue = 1, QualityIssue = 2, PaymentIssue = 3, AdvanceIssue = 4, FeedMedicineCreditIssue = 5, GeneralSupport = 6 }
public enum FarmerSupportTicketStatus { Open = 1, InReview = 2, WaitingForFarmer = 3, Resolved = 4, Closed = 5 }
public enum FarmerSupportAuthorType { Farmer = 1, DairyStaff = 2 }
public enum FarmerPortalMobileChangeStatus { AwaitingVerification = 1, PendingDairyApproval = 2, Applied = 3, Rejected = 4, Cancelled = 5 }
public enum FarmerPortalApprovalStatus { Pending = 1, Approved = 2, Rejected = 3 }

/// <summary>A passwordless portal identity; the Identity user remains unscoped to one tenant.</summary>
public sealed class FarmerPortalAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string IdentityUserId { get; set; }
    public required string MobileNumber { get; set; }
    public required string NormalizedMobileNumber { get; set; }
    public DateTimeOffset MobileVerifiedAtUtc { get; set; }
    public bool IsActive { get; set; } = true;
    public string PreferredCulture { get; set; } = "en-IN";
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastLoginAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class FarmerPortalMembership : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid PortalAccountId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid? InvitationId { get; set; }
    public FarmerPortalMembershipStatus Status { get; set; } = FarmerPortalMembershipStatus.Pending;
    public bool IsActive { get; set; } = true;
    public required string VerifiedMobileHash { get; set; }
    public string? VerifiedBy { get; set; }
    public DateTimeOffset? VerifiedAtUtc { get; set; }
    public string? RevokedBy { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
    public string? RevocationReason { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class FarmerPortalInvitation : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public required string TokenHash { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? ConsumedAtUtc { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
}

/// <summary>Only keyed digests are stored. OTP and delivery destination exist transiently in memory.</summary>
public sealed class FarmerPortalOtpChallenge
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string ChallengeTokenHash { get; set; }
    public required string DestinationHash { get; set; }
    public required string OtpHash { get; set; }
    public FarmerPortalOtpPurpose Purpose { get; set; }
    public Guid? PortalAccountId { get; set; }
    public Guid? InvitationId { get; set; }
    public Guid? MembershipId { get; set; }
    public Guid? MobileChangeRequestId { get; set; }
    public string? RequestIpHash { get; set; }
    public int AttemptCount { get; set; }
    public int MaxAttempts { get; set; } = 5;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? ConsumedAtUtc { get; set; }
    public DateTimeOffset? InvalidatedAtUtc { get; set; }
}

public sealed class FarmerPortalSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PortalAccountId { get; set; }
    public required string IdentityUserId { get; set; }
    public Guid? SelectedMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? LastSeenAtUtc { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
    public string? RevocationReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class FarmerPortalSecurityEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? PortalAccountId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? FarmerId { get; set; }
    public required string EventType { get; set; }
    public required string Outcome { get; set; }
    public string? ActorIdentityUserId { get; set; }
    public string? Details { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class FarmerPortalMobileChangeRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PortalAccountId { get; set; }
    public required string CurrentMobileHash { get; set; }
    public required string CurrentMobileLast4 { get; set; }
    public required string NewMobileNumber { get; set; }
    public required string NewMobileNormalized { get; set; }
    public FarmerPortalMobileChangeStatus Status { get; set; } = FarmerPortalMobileChangeStatus.AwaitingVerification;
    public DateTimeOffset? CurrentMobileVerifiedAtUtc { get; set; }
    public DateTimeOffset? NewMobileVerifiedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? AppliedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class FarmerPortalMobileChangeApproval : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid RequestId { get; set; }
    public Guid MembershipId { get; set; }
    public FarmerPortalApprovalStatus Status { get; set; } = FarmerPortalApprovalStatus.Pending;
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? Reason { get; set; }
}

public sealed class FarmerPortalOutboxEvent : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public required string EventKey { get; set; }
    public FarmerPortalNotificationType Type { get; set; }
    public Guid SourceRecordId { get; set; }
    public string? PayloadJson { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ProcessedAtUtc { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
}

public sealed class FarmerPortalNotification : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid PortalAccountId { get; set; }
    public Guid OutboxEventId { get; set; }
    public FarmerPortalNotificationType Type { get; set; }
    public required string TitleResourceKey { get; set; }
    public required string BodyResourceKey { get; set; }
    public string? ParametersJson { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReadAtUtc { get; set; }
}

public sealed class FarmerPortalNotificationPreference : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid MembershipId { get; set; }
    public FarmerPortalNotificationType Type { get; set; }
    public bool InAppEnabled { get; set; } = true;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class FarmerSupportTicket : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid PortalAccountId { get; set; }
    public required string TicketNumber { get; set; }
    public FarmerSupportTicketType Type { get; set; }
    public FarmerSupportTicketStatus Status { get; set; } = FarmerSupportTicketStatus.Open;
    public string? RelatedRecordType { get; set; }
    public Guid? RelatedRecordId { get; set; }
    public required string Subject { get; set; }
    public required string Description { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class FarmerSupportTicketMessage : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid TicketId { get; set; }
    public FarmerSupportAuthorType AuthorType { get; set; }
    public required string AuthorIdentityUserId { get; set; }
    public required string Message { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class FarmerSupportTicketStatusHistory : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid TicketId { get; set; }
    public FarmerSupportTicketStatus? OldStatus { get; set; }
    public FarmerSupportTicketStatus NewStatus { get; set; }
    public required string ChangedBy { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset ChangedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class FarmerSettlementSlipArtifact : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid SettlementId { get; set; }
    public int Version { get; set; } = 1;
    public required string Culture { get; set; }
    public required string StorageKey { get; set; }
    public required string Sha256 { get; set; }
    public DateTimeOffset GeneratedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string GeneratedBy { get; set; }
}
