using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations;

public partial class AddFarmerPortalModule15 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"ALTER TABLE [RefreshTokens] ADD [FarmerPortalSessionId] uniqueidentifier NULL;");
        migrationBuilder.Sql(@"ALTER TABLE [FarmerSettlements] ADD CONSTRAINT [AK_FarmerSettlements_Id_TenantId] UNIQUE ([Id], [TenantId]);");
        migrationBuilder.Sql(@"CREATE TABLE [FarmerPortalAccounts] (
    [Id] uniqueidentifier NOT NULL,
    [IdentityUserId] nvarchar(450) NOT NULL,
    [MobileNumber] nvarchar(16) NOT NULL,
    [NormalizedMobileNumber] nvarchar(16) NOT NULL,
    [MobileVerifiedAtUtc] datetimeoffset NOT NULL,
    [IsActive] bit NOT NULL,
    [PreferredCulture] varchar(10) NOT NULL,
    [CreatedAtUtc] datetimeoffset NOT NULL,
    [UpdatedAtUtc] datetimeoffset NOT NULL,
    [LastLoginAtUtc] datetimeoffset NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_FarmerPortalAccounts] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FarmerPortalAccounts_AspNetUsers_IdentityUserId] FOREIGN KEY ([IdentityUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
);");
        migrationBuilder.Sql(@"CREATE TABLE [FarmerPortalInvitations] (
    [Id] uniqueidentifier NOT NULL,
    [TenantId] uniqueidentifier NOT NULL,
    [FarmerId] uniqueidentifier NOT NULL,
    [TokenHash] varchar(64) NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [CreatedAtUtc] datetimeoffset NOT NULL,
    [ExpiresAtUtc] datetimeoffset NOT NULL,
    [ConsumedAtUtc] datetimeoffset NULL,
    [RevokedAtUtc] datetimeoffset NULL,
    CONSTRAINT [PK_FarmerPortalInvitations] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_FarmerPortalInvitations_Id_TenantId] UNIQUE ([Id], [TenantId]),
    CONSTRAINT [FK_FarmerPortalInvitations_Farmers_FarmerId_TenantId] FOREIGN KEY ([FarmerId], [TenantId]) REFERENCES [Farmers] ([Id], [TenantId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerPortalInvitations_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
);");
        migrationBuilder.Sql(@"CREATE TABLE [FarmerPortalOutboxEvents] (
    [Id] uniqueidentifier NOT NULL,
    [TenantId] uniqueidentifier NOT NULL,
    [FarmerId] uniqueidentifier NOT NULL,
    [EventKey] nvarchar(160) NOT NULL,
    [Type] nvarchar(32) NOT NULL,
    [SourceRecordId] uniqueidentifier NOT NULL,
    [PayloadJson] nvarchar(2000) NULL,
    [CreatedAtUtc] datetimeoffset NOT NULL,
    [ProcessedAtUtc] datetimeoffset NULL,
    [Attempts] int NOT NULL,
    [LastError] nvarchar(500) NULL,
    CONSTRAINT [PK_FarmerPortalOutboxEvents] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_FarmerPortalOutboxEvents_Id_TenantId] UNIQUE ([Id], [TenantId]),
    CONSTRAINT [FK_FarmerPortalOutboxEvents_Farmers_FarmerId_TenantId] FOREIGN KEY ([FarmerId], [TenantId]) REFERENCES [Farmers] ([Id], [TenantId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerPortalOutboxEvents_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
);");
        migrationBuilder.Sql(@"CREATE TABLE [FarmerPortalSecurityEvents] (
    [Id] uniqueidentifier NOT NULL,
    [PortalAccountId] uniqueidentifier NULL,
    [TenantId] uniqueidentifier NULL,
    [FarmerId] uniqueidentifier NULL,
    [EventType] nvarchar(48) NOT NULL,
    [Outcome] nvarchar(24) NOT NULL,
    [ActorIdentityUserId] nvarchar(450) NULL,
    [Details] nvarchar(1000) NULL,
    [OccurredAtUtc] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FarmerPortalSecurityEvents] PRIMARY KEY ([Id])
);");
        migrationBuilder.Sql(@"CREATE TABLE [FarmerSettlementSlipArtifacts] (
    [Id] uniqueidentifier NOT NULL,
    [TenantId] uniqueidentifier NOT NULL,
    [FarmerId] uniqueidentifier NOT NULL,
    [SettlementId] uniqueidentifier NOT NULL,
    [Version] int NOT NULL,
    [Culture] varchar(10) NOT NULL,
    [StorageKey] nvarchar(300) NOT NULL,
    [Sha256] varchar(64) NOT NULL,
    [GeneratedAtUtc] datetimeoffset NOT NULL,
    [GeneratedBy] nvarchar(450) NOT NULL,
    CONSTRAINT [PK_FarmerSettlementSlipArtifacts] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FarmerSettlementSlipArtifacts_FarmerSettlements_SettlementId_TenantId] FOREIGN KEY ([SettlementId], [TenantId]) REFERENCES [FarmerSettlements] ([Id], [TenantId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerSettlementSlipArtifacts_Farmers_FarmerId_TenantId] FOREIGN KEY ([FarmerId], [TenantId]) REFERENCES [Farmers] ([Id], [TenantId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerSettlementSlipArtifacts_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
);");
        migrationBuilder.Sql(@"CREATE TABLE [FarmerPortalMobileChangeRequests] (
    [Id] uniqueidentifier NOT NULL,
    [PortalAccountId] uniqueidentifier NOT NULL,
    [CurrentMobileHash] varchar(64) NOT NULL,
    [CurrentMobileLast4] nvarchar(4) NOT NULL,
    [NewMobileNumber] nvarchar(16) NOT NULL,
    [NewMobileNormalized] nvarchar(16) NOT NULL,
    [Status] nvarchar(24) NOT NULL,
    [CurrentMobileVerifiedAtUtc] datetimeoffset NULL,
    [NewMobileVerifiedAtUtc] datetimeoffset NULL,
    [CreatedAtUtc] datetimeoffset NOT NULL,
    [AppliedAtUtc] datetimeoffset NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_FarmerPortalMobileChangeRequests] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FarmerPortalMobileChangeRequests_FarmerPortalAccounts_PortalAccountId] FOREIGN KEY ([PortalAccountId]) REFERENCES [FarmerPortalAccounts] ([Id]) ON DELETE NO ACTION
);");
        migrationBuilder.Sql(@"CREATE TABLE [FarmerPortalMemberships] (
    [Id] uniqueidentifier NOT NULL,
    [TenantId] uniqueidentifier NOT NULL,
    [PortalAccountId] uniqueidentifier NOT NULL,
    [FarmerId] uniqueidentifier NOT NULL,
    [InvitationId] uniqueidentifier NULL,
    [Status] nvarchar(16) NOT NULL,
    [IsActive] bit NOT NULL,
    [VerifiedMobileHash] varchar(64) NOT NULL,
    [VerifiedBy] nvarchar(450) NULL,
    [VerifiedAtUtc] datetimeoffset NULL,
    [RevokedBy] nvarchar(450) NULL,
    [RevokedAtUtc] datetimeoffset NULL,
    [RevocationReason] nvarchar(500) NULL,
    [CreatedAtUtc] datetimeoffset NOT NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_FarmerPortalMemberships] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_FarmerPortalMemberships_Id_PortalAccountId] UNIQUE ([Id], [PortalAccountId]),
    CONSTRAINT [AK_FarmerPortalMemberships_Id_TenantId] UNIQUE ([Id], [TenantId]),
    CONSTRAINT [AK_FarmerPortalMemberships_Id_TenantId_FarmerId] UNIQUE ([Id], [TenantId], [FarmerId]),
    CONSTRAINT [FK_FarmerPortalMemberships_FarmerPortalAccounts_PortalAccountId] FOREIGN KEY ([PortalAccountId]) REFERENCES [FarmerPortalAccounts] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerPortalMemberships_FarmerPortalInvitations_InvitationId_TenantId] FOREIGN KEY ([InvitationId], [TenantId]) REFERENCES [FarmerPortalInvitations] ([Id], [TenantId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerPortalMemberships_Farmers_FarmerId_TenantId] FOREIGN KEY ([FarmerId], [TenantId]) REFERENCES [Farmers] ([Id], [TenantId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerPortalMemberships_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
);");
        migrationBuilder.Sql(@"CREATE TABLE [FarmerPortalOtpChallenges] (
    [Id] uniqueidentifier NOT NULL,
    [ChallengeTokenHash] varchar(64) NOT NULL,
    [DestinationHash] varchar(64) NOT NULL,
    [OtpHash] varchar(64) NOT NULL,
    [Purpose] nvarchar(24) NOT NULL,
    [PortalAccountId] uniqueidentifier NULL,
    [InvitationId] uniqueidentifier NULL,
    [MembershipId] uniqueidentifier NULL,
    [MobileChangeRequestId] uniqueidentifier NULL,
    [RequestIpHash] varchar(64) NULL,
    [AttemptCount] int NOT NULL,
    [MaxAttempts] int NOT NULL,
    [CreatedAtUtc] datetimeoffset NOT NULL,
    [ExpiresAtUtc] datetimeoffset NOT NULL,
    [ConsumedAtUtc] datetimeoffset NULL,
    [InvalidatedAtUtc] datetimeoffset NULL,
    CONSTRAINT [PK_FarmerPortalOtpChallenges] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_FarmerPortalOtpChallenges_Attempts] CHECK ([AttemptCount] >= 0 AND [MaxAttempts] BETWEEN 1 AND 10),
    CONSTRAINT [FK_FarmerPortalOtpChallenges_FarmerPortalMobileChangeRequests_MobileChangeRequestId] FOREIGN KEY ([MobileChangeRequestId]) REFERENCES [FarmerPortalMobileChangeRequests] ([Id]) ON DELETE NO ACTION
);");
        migrationBuilder.Sql(@"CREATE TABLE [FarmerPortalMobileChangeApprovals] (
    [Id] uniqueidentifier NOT NULL,
    [TenantId] uniqueidentifier NOT NULL,
    [RequestId] uniqueidentifier NOT NULL,
    [MembershipId] uniqueidentifier NOT NULL,
    [Status] nvarchar(16) NOT NULL,
    [ReviewedBy] nvarchar(450) NULL,
    [ReviewedAtUtc] datetimeoffset NULL,
    [Reason] nvarchar(500) NULL,
    CONSTRAINT [PK_FarmerPortalMobileChangeApprovals] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FarmerPortalMobileChangeApprovals_FarmerPortalMemberships_MembershipId_TenantId] FOREIGN KEY ([MembershipId], [TenantId]) REFERENCES [FarmerPortalMemberships] ([Id], [TenantId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerPortalMobileChangeApprovals_FarmerPortalMobileChangeRequests_RequestId] FOREIGN KEY ([RequestId]) REFERENCES [FarmerPortalMobileChangeRequests] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerPortalMobileChangeApprovals_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
);");
        migrationBuilder.Sql(@"CREATE TABLE [FarmerPortalNotificationPreferences] (
    [Id] uniqueidentifier NOT NULL,
    [TenantId] uniqueidentifier NOT NULL,
    [FarmerId] uniqueidentifier NOT NULL,
    [MembershipId] uniqueidentifier NOT NULL,
    [Type] nvarchar(32) NOT NULL,
    [InAppEnabled] bit NOT NULL,
    [UpdatedAtUtc] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FarmerPortalNotificationPreferences] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FarmerPortalNotificationPreferences_FarmerPortalMemberships_MembershipId_TenantId_FarmerId] FOREIGN KEY ([MembershipId], [TenantId], [FarmerId]) REFERENCES [FarmerPortalMemberships] ([Id], [TenantId], [FarmerId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerPortalNotificationPreferences_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
);");
        migrationBuilder.Sql(@"CREATE TABLE [FarmerPortalNotifications] (
    [Id] uniqueidentifier NOT NULL,
    [TenantId] uniqueidentifier NOT NULL,
    [FarmerId] uniqueidentifier NOT NULL,
    [MembershipId] uniqueidentifier NOT NULL,
    [PortalAccountId] uniqueidentifier NOT NULL,
    [OutboxEventId] uniqueidentifier NOT NULL,
    [Type] nvarchar(32) NOT NULL,
    [TitleResourceKey] nvarchar(80) NOT NULL,
    [BodyResourceKey] nvarchar(80) NOT NULL,
    [ParametersJson] nvarchar(1000) NULL,
    [CreatedAtUtc] datetimeoffset NOT NULL,
    [ReadAtUtc] datetimeoffset NULL,
    CONSTRAINT [PK_FarmerPortalNotifications] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_FarmerPortalNotifications_Id_TenantId] UNIQUE ([Id], [TenantId]),
    CONSTRAINT [FK_FarmerPortalNotifications_FarmerPortalAccounts_PortalAccountId] FOREIGN KEY ([PortalAccountId]) REFERENCES [FarmerPortalAccounts] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerPortalNotifications_FarmerPortalMemberships_MembershipId_TenantId_FarmerId] FOREIGN KEY ([MembershipId], [TenantId], [FarmerId]) REFERENCES [FarmerPortalMemberships] ([Id], [TenantId], [FarmerId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerPortalNotifications_FarmerPortalOutboxEvents_OutboxEventId_TenantId] FOREIGN KEY ([OutboxEventId], [TenantId]) REFERENCES [FarmerPortalOutboxEvents] ([Id], [TenantId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerPortalNotifications_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
);");
        migrationBuilder.Sql(@"CREATE TABLE [FarmerPortalSessions] (
    [Id] uniqueidentifier NOT NULL,
    [PortalAccountId] uniqueidentifier NOT NULL,
    [IdentityUserId] nvarchar(450) NOT NULL,
    [SelectedMembershipId] uniqueidentifier NULL,
    [CreatedAtUtc] datetimeoffset NOT NULL,
    [ExpiresAtUtc] datetimeoffset NOT NULL,
    [LastSeenAtUtc] datetimeoffset NULL,
    [RevokedAtUtc] datetimeoffset NULL,
    [RevocationReason] nvarchar(300) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_FarmerPortalSessions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FarmerPortalSessions_AspNetUsers_IdentityUserId] FOREIGN KEY ([IdentityUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerPortalSessions_FarmerPortalAccounts_PortalAccountId] FOREIGN KEY ([PortalAccountId]) REFERENCES [FarmerPortalAccounts] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerPortalSessions_FarmerPortalMemberships_SelectedMembershipId_PortalAccountId] FOREIGN KEY ([SelectedMembershipId], [PortalAccountId]) REFERENCES [FarmerPortalMemberships] ([Id], [PortalAccountId]) ON DELETE NO ACTION
);");
        migrationBuilder.Sql(@"CREATE TABLE [FarmerSupportTickets] (
    [Id] uniqueidentifier NOT NULL,
    [TenantId] uniqueidentifier NOT NULL,
    [FarmerId] uniqueidentifier NOT NULL,
    [MembershipId] uniqueidentifier NOT NULL,
    [PortalAccountId] uniqueidentifier NOT NULL,
    [TicketNumber] nvarchar(32) NOT NULL,
    [Type] nvarchar(32) NOT NULL,
    [Status] nvarchar(24) NOT NULL,
    [RelatedRecordType] nvarchar(40) NULL,
    [RelatedRecordId] uniqueidentifier NULL,
    [Subject] nvarchar(160) NOT NULL,
    [Description] nvarchar(4000) NOT NULL,
    [CreatedAtUtc] datetimeoffset NOT NULL,
    [UpdatedAtUtc] datetimeoffset NOT NULL,
    [ResolvedAtUtc] datetimeoffset NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_FarmerSupportTickets] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_FarmerSupportTickets_Id_TenantId_FarmerId] UNIQUE ([Id], [TenantId], [FarmerId]),
    CONSTRAINT [FK_FarmerSupportTickets_FarmerPortalMemberships_MembershipId_TenantId_FarmerId] FOREIGN KEY ([MembershipId], [TenantId], [FarmerId]) REFERENCES [FarmerPortalMemberships] ([Id], [TenantId], [FarmerId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerSupportTickets_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
);");
        migrationBuilder.Sql(@"CREATE TABLE [FarmerSupportTicketMessages] (
    [Id] uniqueidentifier NOT NULL,
    [TenantId] uniqueidentifier NOT NULL,
    [FarmerId] uniqueidentifier NOT NULL,
    [TicketId] uniqueidentifier NOT NULL,
    [AuthorType] nvarchar(16) NOT NULL,
    [AuthorIdentityUserId] nvarchar(450) NOT NULL,
    [Message] nvarchar(4000) NOT NULL,
    [CreatedAtUtc] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FarmerSupportTicketMessages] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FarmerSupportTicketMessages_FarmerSupportTickets_TicketId_TenantId_FarmerId] FOREIGN KEY ([TicketId], [TenantId], [FarmerId]) REFERENCES [FarmerSupportTickets] ([Id], [TenantId], [FarmerId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerSupportTicketMessages_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
);");
        migrationBuilder.Sql(@"CREATE TABLE [FarmerSupportTicketStatusHistory] (
    [Id] uniqueidentifier NOT NULL,
    [TenantId] uniqueidentifier NOT NULL,
    [FarmerId] uniqueidentifier NOT NULL,
    [TicketId] uniqueidentifier NOT NULL,
    [OldStatus] nvarchar(24) NULL,
    [NewStatus] nvarchar(24) NOT NULL,
    [ChangedBy] nvarchar(450) NOT NULL,
    [Reason] nvarchar(500) NULL,
    [ChangedAtUtc] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FarmerSupportTicketStatusHistory] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FarmerSupportTicketStatusHistory_FarmerSupportTickets_TicketId_TenantId_FarmerId] FOREIGN KEY ([TicketId], [TenantId], [FarmerId]) REFERENCES [FarmerSupportTickets] ([Id], [TenantId], [FarmerId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FarmerSupportTicketStatusHistory_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_RefreshTokens_FarmerPortalSessionId] ON [RefreshTokens] ([FarmerPortalSessionId]);");
        migrationBuilder.Sql(@"CREATE UNIQUE INDEX [IX_FarmerPortalAccounts_IdentityUserId] ON [FarmerPortalAccounts] ([IdentityUserId]);");
        migrationBuilder.Sql(@"CREATE UNIQUE INDEX [IX_FarmerPortalAccounts_NormalizedMobileNumber] ON [FarmerPortalAccounts] ([NormalizedMobileNumber]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalInvitations_FarmerId_TenantId] ON [FarmerPortalInvitations] ([FarmerId], [TenantId]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalInvitations_TenantId_FarmerId_ExpiresAtUtc] ON [FarmerPortalInvitations] ([TenantId], [FarmerId], [ExpiresAtUtc]);");
        migrationBuilder.Sql(@"CREATE UNIQUE INDEX [IX_FarmerPortalInvitations_TokenHash] ON [FarmerPortalInvitations] ([TokenHash]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalMemberships_FarmerId_TenantId] ON [FarmerPortalMemberships] ([FarmerId], [TenantId]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalMemberships_InvitationId_TenantId] ON [FarmerPortalMemberships] ([InvitationId], [TenantId]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalMemberships_PortalAccountId_Status_IsActive] ON [FarmerPortalMemberships] ([PortalAccountId], [Status], [IsActive]);");
        migrationBuilder.Sql(@"CREATE UNIQUE INDEX [IX_FarmerPortalMemberships_PortalAccountId_TenantId_FarmerId] ON [FarmerPortalMemberships] ([PortalAccountId], [TenantId], [FarmerId]);");
        migrationBuilder.Sql(@"CREATE UNIQUE INDEX [UX_FarmerPortalMemberships_ActiveFarmer] ON [FarmerPortalMemberships] ([TenantId], [FarmerId]) WHERE [IsActive] = 1 AND [Status] = 'Verified';");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalMobileChangeApprovals_MembershipId_TenantId] ON [FarmerPortalMobileChangeApprovals] ([MembershipId], [TenantId]);");
        migrationBuilder.Sql(@"CREATE UNIQUE INDEX [IX_FarmerPortalMobileChangeApprovals_RequestId_MembershipId] ON [FarmerPortalMobileChangeApprovals] ([RequestId], [MembershipId]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalMobileChangeApprovals_TenantId] ON [FarmerPortalMobileChangeApprovals] ([TenantId]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalMobileChangeRequests_PortalAccountId_Status] ON [FarmerPortalMobileChangeRequests] ([PortalAccountId], [Status]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalNotificationPreferences_MembershipId_TenantId_FarmerId] ON [FarmerPortalNotificationPreferences] ([MembershipId], [TenantId], [FarmerId]);");
        migrationBuilder.Sql(@"CREATE UNIQUE INDEX [IX_FarmerPortalNotificationPreferences_MembershipId_Type] ON [FarmerPortalNotificationPreferences] ([MembershipId], [Type]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalNotificationPreferences_TenantId] ON [FarmerPortalNotificationPreferences] ([TenantId]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalNotifications_MembershipId_TenantId_FarmerId] ON [FarmerPortalNotifications] ([MembershipId], [TenantId], [FarmerId]);");
        migrationBuilder.Sql(@"CREATE UNIQUE INDEX [IX_FarmerPortalNotifications_OutboxEventId_MembershipId] ON [FarmerPortalNotifications] ([OutboxEventId], [MembershipId]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalNotifications_OutboxEventId_TenantId] ON [FarmerPortalNotifications] ([OutboxEventId], [TenantId]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalNotifications_PortalAccountId_MembershipId_CreatedAtUtc] ON [FarmerPortalNotifications] ([PortalAccountId], [MembershipId], [CreatedAtUtc]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalNotifications_TenantId] ON [FarmerPortalNotifications] ([TenantId]);");
        migrationBuilder.Sql(@"CREATE UNIQUE INDEX [IX_FarmerPortalOtpChallenges_ChallengeTokenHash] ON [FarmerPortalOtpChallenges] ([ChallengeTokenHash]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalOtpChallenges_DestinationHash_CreatedAtUtc] ON [FarmerPortalOtpChallenges] ([DestinationHash], [CreatedAtUtc]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalOtpChallenges_MobileChangeRequestId] ON [FarmerPortalOtpChallenges] ([MobileChangeRequestId]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalOtpChallenges_RequestIpHash_CreatedAtUtc] ON [FarmerPortalOtpChallenges] ([RequestIpHash], [CreatedAtUtc]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalOutboxEvents_FarmerId_TenantId] ON [FarmerPortalOutboxEvents] ([FarmerId], [TenantId]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalOutboxEvents_ProcessedAtUtc_CreatedAtUtc] ON [FarmerPortalOutboxEvents] ([ProcessedAtUtc], [CreatedAtUtc]);");
        migrationBuilder.Sql(@"CREATE UNIQUE INDEX [IX_FarmerPortalOutboxEvents_TenantId_EventKey] ON [FarmerPortalOutboxEvents] ([TenantId], [EventKey]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalSecurityEvents_PortalAccountId_OccurredAtUtc] ON [FarmerPortalSecurityEvents] ([PortalAccountId], [OccurredAtUtc]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalSecurityEvents_TenantId_FarmerId_OccurredAtUtc] ON [FarmerPortalSecurityEvents] ([TenantId], [FarmerId], [OccurredAtUtc]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalSessions_IdentityUserId] ON [FarmerPortalSessions] ([IdentityUserId]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalSessions_PortalAccountId_RevokedAtUtc_ExpiresAtUtc] ON [FarmerPortalSessions] ([PortalAccountId], [RevokedAtUtc], [ExpiresAtUtc]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerPortalSessions_SelectedMembershipId_PortalAccountId] ON [FarmerPortalSessions] ([SelectedMembershipId], [PortalAccountId]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerSettlementSlipArtifacts_FarmerId_TenantId] ON [FarmerSettlementSlipArtifacts] ([FarmerId], [TenantId]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerSettlementSlipArtifacts_SettlementId_TenantId] ON [FarmerSettlementSlipArtifacts] ([SettlementId], [TenantId]);");
        migrationBuilder.Sql(@"CREATE UNIQUE INDEX [IX_FarmerSettlementSlipArtifacts_TenantId_SettlementId_Version] ON [FarmerSettlementSlipArtifacts] ([TenantId], [SettlementId], [Version]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerSupportTicketMessages_TenantId_TicketId_CreatedAtUtc] ON [FarmerSupportTicketMessages] ([TenantId], [TicketId], [CreatedAtUtc]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerSupportTicketMessages_TicketId_TenantId_FarmerId] ON [FarmerSupportTicketMessages] ([TicketId], [TenantId], [FarmerId]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerSupportTickets_MembershipId_TenantId_FarmerId] ON [FarmerSupportTickets] ([MembershipId], [TenantId], [FarmerId]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerSupportTickets_PortalAccountId_Status_UpdatedAtUtc] ON [FarmerSupportTickets] ([PortalAccountId], [Status], [UpdatedAtUtc]);");
        migrationBuilder.Sql(@"CREATE UNIQUE INDEX [IX_FarmerSupportTickets_TenantId_TicketNumber] ON [FarmerSupportTickets] ([TenantId], [TicketNumber]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerSupportTicketStatusHistory_TenantId_TicketId_ChangedAtUtc] ON [FarmerSupportTicketStatusHistory] ([TenantId], [TicketId], [ChangedAtUtc]);");
        migrationBuilder.Sql(@"CREATE INDEX [IX_FarmerSupportTicketStatusHistory_TicketId_TenantId_FarmerId] ON [FarmerSupportTicketStatusHistory] ([TicketId], [TenantId], [FarmerId]);");
        migrationBuilder.Sql(@"ALTER TABLE [RefreshTokens] ADD CONSTRAINT [FK_RefreshTokens_FarmerPortalSessions_FarmerPortalSessionId] FOREIGN KEY ([FarmerPortalSessionId]) REFERENCES [FarmerPortalSessions] ([Id]) ON DELETE NO ACTION;");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"ALTER TABLE [RefreshTokens] DROP CONSTRAINT [FK_RefreshTokens_FarmerPortalSessions_FarmerPortalSessionId];");
        migrationBuilder.Sql(@"DROP TABLE [FarmerPortalMobileChangeApprovals];");
        migrationBuilder.Sql(@"DROP TABLE [FarmerPortalNotificationPreferences];");
        migrationBuilder.Sql(@"DROP TABLE [FarmerPortalNotifications];");
        migrationBuilder.Sql(@"DROP TABLE [FarmerPortalOtpChallenges];");
        migrationBuilder.Sql(@"DROP TABLE [FarmerPortalSecurityEvents];");
        migrationBuilder.Sql(@"DROP TABLE [FarmerPortalSessions];");
        migrationBuilder.Sql(@"DROP TABLE [FarmerSettlementSlipArtifacts];");
        migrationBuilder.Sql(@"DROP TABLE [FarmerSupportTicketMessages];");
        migrationBuilder.Sql(@"DROP TABLE [FarmerSupportTicketStatusHistory];");
        migrationBuilder.Sql(@"DROP TABLE [FarmerPortalOutboxEvents];");
        migrationBuilder.Sql(@"DROP TABLE [FarmerPortalMobileChangeRequests];");
        migrationBuilder.Sql(@"DROP TABLE [FarmerSupportTickets];");
        migrationBuilder.Sql(@"DROP TABLE [FarmerPortalMemberships];");
        migrationBuilder.Sql(@"DROP TABLE [FarmerPortalAccounts];");
        migrationBuilder.Sql(@"DROP TABLE [FarmerPortalInvitations];");
        migrationBuilder.Sql(@"DROP INDEX [IX_RefreshTokens_FarmerPortalSessionId] ON [RefreshTokens];");
        migrationBuilder.Sql(@"ALTER TABLE [FarmerSettlements] DROP CONSTRAINT [AK_FarmerSettlements_Id_TenantId];");
        migrationBuilder.Sql(@"DECLARE @var nvarchar(max);
SELECT @var = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[RefreshTokens]') AND [c].[name] = N'FarmerPortalSessionId');
IF @var IS NOT NULL EXEC(N'ALTER TABLE [RefreshTokens] DROP CONSTRAINT ' + @var + ';');
ALTER TABLE [RefreshTokens] DROP COLUMN [FarmerPortalSessionId];");
    }
}
