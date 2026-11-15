using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

internal static class FarmerPortalModel
{
    public static void Tenant<TEntity>(EntityTypeBuilder<TEntity> b) where TEntity : class, ITenantOwnedEntity
        => b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);

    public static PropertyBuilder<byte[]> Version(PropertyBuilder<byte[]> property) => property.IsRowVersion();
}

public sealed class FarmerPortalAccountConfiguration : IEntityTypeConfiguration<FarmerPortalAccount>
{
    public void Configure(EntityTypeBuilder<FarmerPortalAccount> b)
    {
        b.ToTable("FarmerPortalAccounts"); b.HasKey(x => x.Id);
        b.Property(x => x.IdentityUserId).HasMaxLength(450).IsRequired();
        b.Property(x => x.MobileNumber).HasMaxLength(16).IsRequired();
        b.Property(x => x.NormalizedMobileNumber).HasMaxLength(16).IsRequired();
        b.Property(x => x.PreferredCulture).HasMaxLength(10).IsUnicode(false).IsRequired();
        FarmerPortalModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => x.IdentityUserId).IsUnique(); b.HasIndex(x => x.NormalizedMobileNumber).IsUnique();
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.IdentityUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FarmerPortalMembershipConfiguration : IEntityTypeConfiguration<FarmerPortalMembership>
{
    public void Configure(EntityTypeBuilder<FarmerPortalMembership> b)
    {
        b.ToTable("FarmerPortalMemberships"); b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.Id, x.PortalAccountId });
        b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.HasAlternateKey(x => new { x.Id, x.TenantId, x.FarmerId });
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.VerifiedMobileHash).HasMaxLength(64).IsUnicode(false).IsRequired();
        b.Property(x => x.VerifiedBy).HasMaxLength(450); b.Property(x => x.RevokedBy).HasMaxLength(450);
        b.Property(x => x.RevocationReason).HasMaxLength(500); FarmerPortalModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.PortalAccountId, x.TenantId, x.FarmerId }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.FarmerId }).IsUnique()
            .HasFilter("[IsActive] = 1 AND [Status] = 'Verified'").HasDatabaseName("UX_FarmerPortalMemberships_ActiveFarmer");
        b.HasIndex(x => new { x.PortalAccountId, x.Status, x.IsActive });
        b.HasOne<FarmerPortalAccount>().WithMany().HasForeignKey(x => x.PortalAccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Farmer>().WithMany().HasForeignKey(x => new { x.FarmerId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<FarmerPortalInvitation>().WithMany().HasForeignKey(x => new { x.InvitationId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        FarmerPortalModel.Tenant(b);
    }
}

public sealed class FarmerPortalInvitationConfiguration : IEntityTypeConfiguration<FarmerPortalInvitation>
{
    public void Configure(EntityTypeBuilder<FarmerPortalInvitation> b)
    {
        b.ToTable("FarmerPortalInvitations"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.TokenHash).HasMaxLength(64).IsUnicode(false).IsRequired();
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => x.TokenHash).IsUnique(); b.HasIndex(x => new { x.TenantId, x.FarmerId, x.ExpiresAtUtc });
        b.HasOne<Farmer>().WithMany().HasForeignKey(x => new { x.FarmerId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        FarmerPortalModel.Tenant(b);
    }
}

public sealed class FarmerPortalOtpChallengeConfiguration : IEntityTypeConfiguration<FarmerPortalOtpChallenge>
{
    public void Configure(EntityTypeBuilder<FarmerPortalOtpChallenge> b)
    {
        b.ToTable("FarmerPortalOtpChallenges", t => t.HasCheckConstraint("CK_FarmerPortalOtpChallenges_Attempts", "[AttemptCount] >= 0 AND [MaxAttempts] BETWEEN 1 AND 10"));
        b.HasKey(x => x.Id); b.Property(x => x.ChallengeTokenHash).HasMaxLength(64).IsUnicode(false).IsRequired();
        b.Property(x => x.DestinationHash).HasMaxLength(64).IsUnicode(false).IsRequired();
        b.Property(x => x.OtpHash).HasMaxLength(64).IsUnicode(false).IsRequired();
        b.Property(x => x.Purpose).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.RequestIpHash).HasMaxLength(64).IsUnicode(false);
        b.HasIndex(x => x.ChallengeTokenHash).IsUnique(); b.HasIndex(x => new { x.DestinationHash, x.CreatedAtUtc });
        b.HasIndex(x => new { x.RequestIpHash, x.CreatedAtUtc });
        b.HasOne<FarmerPortalMobileChangeRequest>().WithMany().HasForeignKey(x => x.MobileChangeRequestId)
            .OnDelete(DeleteBehavior.Restrict).IsRequired(false);
    }
}

public sealed class FarmerPortalSessionConfiguration : IEntityTypeConfiguration<FarmerPortalSession>
{
    public void Configure(EntityTypeBuilder<FarmerPortalSession> b)
    {
        b.ToTable("FarmerPortalSessions"); b.HasKey(x => x.Id); b.Property(x => x.IdentityUserId).HasMaxLength(450).IsRequired();
        b.Property(x => x.RevocationReason).HasMaxLength(300); FarmerPortalModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.PortalAccountId, x.RevokedAtUtc, x.ExpiresAtUtc });
        b.HasOne<FarmerPortalAccount>().WithMany().HasForeignKey(x => x.PortalAccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.IdentityUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<FarmerPortalMembership>().WithMany().HasForeignKey(x => new { x.SelectedMembershipId, x.PortalAccountId })
            .HasPrincipalKey(x => new { x.Id, x.PortalAccountId }).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
    }
}

public sealed class FarmerPortalSecurityEventConfiguration : IEntityTypeConfiguration<FarmerPortalSecurityEvent>
{
    public void Configure(EntityTypeBuilder<FarmerPortalSecurityEvent> b)
    {
        b.ToTable("FarmerPortalSecurityEvents"); b.HasKey(x => x.Id);
        b.Property(x => x.EventType).HasMaxLength(48).IsRequired(); b.Property(x => x.Outcome).HasMaxLength(24).IsRequired();
        b.Property(x => x.ActorIdentityUserId).HasMaxLength(450); b.Property(x => x.Details).HasMaxLength(1000);
        b.HasIndex(x => new { x.PortalAccountId, x.OccurredAtUtc }); b.HasIndex(x => new { x.TenantId, x.FarmerId, x.OccurredAtUtc });
    }
}

public sealed class FarmerPortalMobileChangeConfiguration : IEntityTypeConfiguration<FarmerPortalMobileChangeRequest>
{
    public void Configure(EntityTypeBuilder<FarmerPortalMobileChangeRequest> b)
    {
        b.ToTable("FarmerPortalMobileChangeRequests"); b.HasKey(x => x.Id);
        b.Property(x => x.CurrentMobileHash).HasMaxLength(64).IsUnicode(false).IsRequired();
        b.Property(x => x.CurrentMobileLast4).HasMaxLength(4).IsRequired();
        b.Property(x => x.NewMobileNumber).HasMaxLength(16).IsRequired(); b.Property(x => x.NewMobileNormalized).HasMaxLength(16).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24); FarmerPortalModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.PortalAccountId, x.Status });
        b.HasOne<FarmerPortalAccount>().WithMany().HasForeignKey(x => x.PortalAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FarmerPortalMobileChangeApprovalConfiguration : IEntityTypeConfiguration<FarmerPortalMobileChangeApproval>
{
    public void Configure(EntityTypeBuilder<FarmerPortalMobileChangeApproval> b)
    {
        b.ToTable("FarmerPortalMobileChangeApprovals"); b.HasKey(x => x.Id);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16); b.Property(x => x.ReviewedBy).HasMaxLength(450);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasIndex(x => new { x.RequestId, x.MembershipId }).IsUnique();
        b.HasOne<FarmerPortalMobileChangeRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<FarmerPortalMembership>().WithMany().HasForeignKey(x => new { x.MembershipId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        FarmerPortalModel.Tenant(b);
    }
}

public sealed class FarmerPortalOutboxConfiguration : IEntityTypeConfiguration<FarmerPortalOutboxEvent>
{
    public void Configure(EntityTypeBuilder<FarmerPortalOutboxEvent> b)
    {
        b.ToTable("FarmerPortalOutboxEvents"); b.HasKey(x => x.Id);
        b.Property(x => x.EventKey).HasMaxLength(160).IsRequired(); b.Property(x => x.Type).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.PayloadJson).HasMaxLength(2000); b.Property(x => x.LastError).HasMaxLength(500);
        b.HasIndex(x => new { x.TenantId, x.EventKey }).IsUnique(); b.HasIndex(x => new { x.ProcessedAtUtc, x.CreatedAtUtc });
        b.HasOne<Farmer>().WithMany().HasForeignKey(x => new { x.FarmerId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        FarmerPortalModel.Tenant(b);
    }
}

public sealed class FarmerPortalNotificationConfiguration : IEntityTypeConfiguration<FarmerPortalNotification>
{
    public void Configure(EntityTypeBuilder<FarmerPortalNotification> b)
    {
        b.ToTable("FarmerPortalNotifications"); b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.TitleResourceKey).HasMaxLength(80).IsRequired(); b.Property(x => x.BodyResourceKey).HasMaxLength(80).IsRequired();
        b.Property(x => x.ParametersJson).HasMaxLength(1000);
        b.HasIndex(x => new { x.PortalAccountId, x.MembershipId, x.CreatedAtUtc });
        b.HasIndex(x => new { x.OutboxEventId, x.MembershipId }).IsUnique();
        b.HasOne<FarmerPortalMembership>().WithMany().HasForeignKey(x => new { x.MembershipId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<FarmerPortalAccount>().WithMany().HasForeignKey(x => x.PortalAccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<FarmerPortalOutboxEvent>().WithMany().HasForeignKey(x => new { x.OutboxEventId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        FarmerPortalModel.Tenant(b);
    }
}

public sealed class FarmerPortalNotificationPreferenceConfiguration : IEntityTypeConfiguration<FarmerPortalNotificationPreference>
{
    public void Configure(EntityTypeBuilder<FarmerPortalNotificationPreference> b)
    {
        b.ToTable("FarmerPortalNotificationPreferences"); b.HasKey(x => x.Id);
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(32);
        b.HasIndex(x => new { x.MembershipId, x.Type }).IsUnique();
        b.HasOne<FarmerPortalMembership>().WithMany().HasForeignKey(x => new { x.MembershipId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        FarmerPortalModel.Tenant(b);
    }
}

public sealed class FarmerSupportTicketConfiguration : IEntityTypeConfiguration<FarmerSupportTicket>
{
    public void Configure(EntityTypeBuilder<FarmerSupportTicket> b)
    {
        b.ToTable("FarmerSupportTickets"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId, x.FarmerId });
        b.Property(x => x.TicketNumber).HasMaxLength(32).IsRequired(); b.Property(x => x.Type).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24); b.Property(x => x.RelatedRecordType).HasMaxLength(40);
        b.Property(x => x.Subject).HasMaxLength(160).IsRequired(); b.Property(x => x.Description).HasMaxLength(4000).IsRequired();
        FarmerPortalModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.TicketNumber }).IsUnique();
        b.HasIndex(x => new { x.PortalAccountId, x.Status, x.UpdatedAtUtc });
        b.HasOne<FarmerPortalMembership>().WithMany().HasForeignKey(x => new { x.MembershipId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        FarmerPortalModel.Tenant(b);
    }
}

public sealed class FarmerSupportTicketMessageConfiguration : IEntityTypeConfiguration<FarmerSupportTicketMessage>
{
    public void Configure(EntityTypeBuilder<FarmerSupportTicketMessage> b)
    {
        b.ToTable("FarmerSupportTicketMessages"); b.HasKey(x => x.Id);
        b.Property(x => x.AuthorType).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.AuthorIdentityUserId).HasMaxLength(450).IsRequired(); b.Property(x => x.Message).HasMaxLength(4000).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.TicketId, x.CreatedAtUtc });
        b.HasOne<FarmerSupportTicket>().WithMany().HasForeignKey(x => new { x.TicketId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        FarmerPortalModel.Tenant(b);
    }
}

public sealed class FarmerSupportTicketStatusHistoryConfiguration : IEntityTypeConfiguration<FarmerSupportTicketStatusHistory>
{
    public void Configure(EntityTypeBuilder<FarmerSupportTicketStatusHistory> b)
    {
        b.ToTable("FarmerSupportTicketStatusHistory"); b.HasKey(x => x.Id);
        b.Property(x => x.OldStatus).HasConversion<string>().HasMaxLength(24); b.Property(x => x.NewStatus).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.ChangedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.Reason).HasMaxLength(500);
        b.HasIndex(x => new { x.TenantId, x.TicketId, x.ChangedAtUtc });
        b.HasOne<FarmerSupportTicket>().WithMany().HasForeignKey(x => new { x.TicketId, x.TenantId, x.FarmerId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId, x.FarmerId }).OnDelete(DeleteBehavior.Restrict);
        FarmerPortalModel.Tenant(b);
    }
}

public sealed class FarmerSettlementSlipArtifactConfiguration : IEntityTypeConfiguration<FarmerSettlementSlipArtifact>
{
    public void Configure(EntityTypeBuilder<FarmerSettlementSlipArtifact> b)
    {
        b.ToTable("FarmerSettlementSlipArtifacts"); b.HasKey(x => x.Id);
        b.Property(x => x.Culture).HasMaxLength(10).IsUnicode(false).IsRequired();
        b.Property(x => x.StorageKey).HasMaxLength(300).IsRequired(); b.Property(x => x.Sha256).HasMaxLength(64).IsUnicode(false).IsRequired();
        b.Property(x => x.GeneratedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.SettlementId, x.Version }).IsUnique();
        b.HasOne<FarmerSettlement>().WithMany().HasForeignKey(x => new { x.SettlementId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Farmer>().WithMany().HasForeignKey(x => new { x.FarmerId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        FarmerPortalModel.Tenant(b);
    }
}
