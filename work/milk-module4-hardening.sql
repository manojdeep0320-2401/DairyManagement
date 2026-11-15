IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE TABLE [AspNetRoles] (
        [Id] nvarchar(450) NOT NULL,
        [Description] nvarchar(500) NULL,
        [Name] nvarchar(256) NULL,
        [NormalizedName] nvarchar(256) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
    );
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE TABLE [Tenants] (
        [Id] uniqueidentifier NOT NULL,
        [DairyName] nvarchar(160) NOT NULL,
        [TenantCode] nvarchar(20) NOT NULL,
        [OwnerName] nvarchar(160) NOT NULL,
        [MobileNumber] nvarchar(32) NOT NULL,
        [Email] nvarchar(256) NULL,
        [Address] nvarchar(max) NULL,
        [Village] nvarchar(max) NULL,
        [District] nvarchar(max) NULL,
        [State] nvarchar(max) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        CONSTRAINT [PK_Tenants] PRIMARY KEY ([Id])
    );
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE TABLE [AspNetRoleClaims] (
        [Id] int NOT NULL IDENTITY,
        [RoleId] nvarchar(450) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
    );
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE TABLE [AspNetUsers] (
        [Id] nvarchar(450) NOT NULL,
        [FullName] nvarchar(160) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [TenantId] uniqueidentifier NULL,
        [LastLoginAt] datetimeoffset NULL,
        [UserName] nvarchar(256) NULL,
        [NormalizedUserName] nvarchar(256) NULL,
        [Email] nvarchar(256) NULL,
        [NormalizedEmail] nvarchar(256) NULL,
        [EmailConfirmed] bit NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [SecurityStamp] nvarchar(max) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        [PhoneNumber] nvarchar(max) NULL,
        [PhoneNumberConfirmed] bit NOT NULL,
        [TwoFactorEnabled] bit NOT NULL,
        [LockoutEnd] datetimeoffset NULL,
        [LockoutEnabled] bit NOT NULL,
        [AccessFailedCount] int NOT NULL,
        CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUsers_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
    );
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE TABLE [AspNetUserClaims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] nvarchar(450) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE TABLE [AspNetUserLogins] (
        [LoginProvider] nvarchar(450) NOT NULL,
        [ProviderKey] nvarchar(450) NOT NULL,
        [ProviderDisplayName] nvarchar(max) NULL,
        [UserId] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE TABLE [AspNetUserRoles] (
        [UserId] nvarchar(450) NOT NULL,
        [RoleId] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE TABLE [AspNetUserTokens] (
        [UserId] nvarchar(450) NOT NULL,
        [LoginProvider] nvarchar(450) NOT NULL,
        [Name] nvarchar(450) NOT NULL,
        [Value] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE TABLE [RefreshTokens] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] nvarchar(450) NOT NULL,
        [TokenHash] nvarchar(64) NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [ExpiresAt] datetimeoffset NOT NULL,
        [RevokedAt] datetimeoffset NULL,
        [ReplacedByTokenId] uniqueidentifier NULL,
        CONSTRAINT [PK_RefreshTokens] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RefreshTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_RefreshTokens_RefreshTokens_ReplacedByTokenId] FOREIGN KEY ([ReplacedByTokenId]) REFERENCES [RefreshTokens] ([Id])
    );
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL;
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]);
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE INDEX [IX_AspNetUsers_TenantId] ON [AspNetUsers] ([TenantId]);
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL;
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE INDEX [IX_RefreshTokens_ReplacedByTokenId] ON [RefreshTokens] ([ReplacedByTokenId]);
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE UNIQUE INDEX [IX_RefreshTokens_TokenHash] ON [RefreshTokens] ([TokenHash]);
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE INDEX [IX_RefreshTokens_UserId_ExpiresAt] ON [RefreshTokens] ([UserId], [ExpiresAt]);
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE INDEX [IX_Tenants_IsActive] ON [Tenants] ([IsActive]);
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN

    CREATE UNIQUE INDEX [IX_Tenants_TenantCode] ON [Tenants] ([TenantCode]);
            
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110090000_InitialIdentityAndTenant'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110090000_InitialIdentityAndTenant', N'10.0.14');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110150000_AddFarmers'
)
BEGIN
    CREATE TABLE [Farmers] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [FarmerCode] nvarchar(24) NOT NULL,
        [FullName] nvarchar(160) NOT NULL,
        [FatherName] nvarchar(160) NULL,
        [MobileNumber] nvarchar(13) NOT NULL,
        [AlternateMobileNumber] nvarchar(13) NULL,
        [Address] nvarchar(500) NULL,
        [Village] nvarchar(120) NOT NULL,
        [District] nvarchar(120) NOT NULL,
        [State] nvarchar(100) NOT NULL,
        [Pincode] nvarchar(6) NOT NULL,
        [RegistrationDate] date NOT NULL,
        [IsActive] bit NOT NULL,
        [Remarks] nvarchar(1000) NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] nvarchar(450) NOT NULL,
        [UpdatedBy] nvarchar(450) NULL,
        CONSTRAINT [PK_Farmers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Farmers_AspNetUsers_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Farmers_AspNetUsers_UpdatedBy] FOREIGN KEY ([UpdatedBy]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Farmers_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110150000_AddFarmers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Farmers_TenantId_FarmerCode] ON [Farmers] ([TenantId], [FarmerCode]) WHERE [TenantId] IS NOT NULL AND [FarmerCode] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110150000_AddFarmers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Farmers_TenantId_MobileNumber_Active] ON [Farmers] ([TenantId], [MobileNumber]) WHERE [IsActive] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110150000_AddFarmers'
)
BEGIN
    CREATE INDEX [IX_Farmers_TenantId_Village_FullName] ON [Farmers] ([TenantId], [Village], [FullName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110150000_AddFarmers'
)
BEGIN
    CREATE INDEX [IX_Farmers_TenantId_Status_RegistrationDate] ON [Farmers] ([TenantId], [IsActive], [RegistrationDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110150000_AddFarmers'
)
BEGIN
    CREATE INDEX [IX_Farmers_CreatedBy] ON [Farmers] ([CreatedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110150000_AddFarmers'
)
BEGIN
    CREATE INDEX [IX_Farmers_UpdatedBy] ON [Farmers] ([UpdatedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110150000_AddFarmers'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110150000_AddFarmers', N'10.0.14');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD CONSTRAINT [AK_AspNetUsers_Id_TenantId] UNIQUE ([Id], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE TABLE [TenantCodeCounters] (
        [TenantId] uniqueidentifier NOT NULL,
        [CodeType] nvarchar(32) NOT NULL,
        [LastValue] int NOT NULL,
        CONSTRAINT [PK_TenantCodeCounters] PRIMARY KEY ([TenantId], [CodeType]),
        CONSTRAINT [FK_TenantCodeCounters_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE TABLE [Collectors] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [ApplicationUserId] nvarchar(450) NULL,
        [CollectorCode] nvarchar(24) NOT NULL,
        [FullName] nvarchar(160) NOT NULL,
        [FatherName] nvarchar(160) NULL,
        [MobileNumber] nvarchar(13) NOT NULL,
        [AlternateMobileNumber] nvarchar(13) NULL,
        [Address] nvarchar(500) NULL,
        [Village] nvarchar(120) NULL,
        [District] nvarchar(120) NULL,
        [State] nvarchar(100) NULL,
        [Pincode] nvarchar(6) NULL,
        [JoiningDate] date NOT NULL,
        [EmploymentType] nvarchar(24) NOT NULL,
        [IsActive] bit NOT NULL,
        [Remarks] nvarchar(1000) NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] nvarchar(450) NOT NULL,
        [UpdatedBy] nvarchar(450) NULL,
        CONSTRAINT [PK_Collectors] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_Collectors_Id_TenantId] UNIQUE ([Id], [TenantId]),
        CONSTRAINT [FK_Collectors_AspNetUsers_ApplicationUserId_TenantId] FOREIGN KEY ([ApplicationUserId], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Collectors_AspNetUsers_CreatedBy_TenantId] FOREIGN KEY ([CreatedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Collectors_AspNetUsers_UpdatedBy_TenantId] FOREIGN KEY ([UpdatedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Collectors_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE TABLE [CollectionRoutes] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [RouteCode] nvarchar(24) NOT NULL,
        [RouteName] nvarchar(120) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] nvarchar(450) NOT NULL,
        [UpdatedBy] nvarchar(450) NULL,
        CONSTRAINT [PK_CollectionRoutes] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_CollectionRoutes_Id_TenantId] UNIQUE ([Id], [TenantId]),
        CONSTRAINT [FK_CollectionRoutes_AspNetUsers_CreatedBy_TenantId] FOREIGN KEY ([CreatedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CollectionRoutes_AspNetUsers_UpdatedBy_TenantId] FOREIGN KEY ([UpdatedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CollectionRoutes_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE TABLE [Villages] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [VillageName] nvarchar(120) NOT NULL,
        [District] nvarchar(120) NOT NULL,
        [State] nvarchar(100) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] nvarchar(450) NOT NULL,
        [UpdatedBy] nvarchar(450) NULL,
        CONSTRAINT [PK_Villages] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_Villages_Id_TenantId] UNIQUE ([Id], [TenantId]),
        CONSTRAINT [FK_Villages_AspNetUsers_CreatedBy_TenantId] FOREIGN KEY ([CreatedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Villages_AspNetUsers_UpdatedBy_TenantId] FOREIGN KEY ([UpdatedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Villages_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE TABLE [OperationalAuditLogs] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [EntityType] nvarchar(64) NOT NULL,
        [EntityId] uniqueidentifier NOT NULL,
        [ActionName] nvarchar(64) NOT NULL,
        [PerformedBy] nvarchar(450) NOT NULL,
        [Timestamp] datetimeoffset NOT NULL,
        [Details] nvarchar(1000) NULL,
        CONSTRAINT [PK_OperationalAuditLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_OperationalAuditLogs_AspNetUsers_PerformedBy_TenantId] FOREIGN KEY ([PerformedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_OperationalAuditLogs_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE TABLE [RouteVillages] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [RouteId] uniqueidentifier NOT NULL,
        [VillageId] uniqueidentifier NOT NULL,
        [StopOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] nvarchar(450) NOT NULL,
        [UpdatedBy] nvarchar(450) NULL,
        CONSTRAINT [PK_RouteVillages] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RouteVillages_AspNetUsers_CreatedBy_TenantId] FOREIGN KEY ([CreatedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_RouteVillages_AspNetUsers_UpdatedBy_TenantId] FOREIGN KEY ([UpdatedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_RouteVillages_CollectionRoutes_RouteId_TenantId] FOREIGN KEY ([RouteId], [TenantId]) REFERENCES [CollectionRoutes] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_RouteVillages_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_RouteVillages_Villages_VillageId_TenantId] FOREIGN KEY ([VillageId], [TenantId]) REFERENCES [Villages] ([Id], [TenantId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE TABLE [CollectorRouteAssignments] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CollectorId] uniqueidentifier NOT NULL,
        [RouteId] uniqueidentifier NOT NULL,
        [ShiftType] nvarchar(24) NOT NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [CreatedBy] nvarchar(450) NOT NULL,
        [EndedAt] datetimeoffset NULL,
        [EndedBy] nvarchar(450) NULL,
        CONSTRAINT [PK_CollectorRouteAssignments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CollectorRouteAssignments_AspNetUsers_CreatedBy_TenantId] FOREIGN KEY ([CreatedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CollectorRouteAssignments_AspNetUsers_EndedBy_TenantId] FOREIGN KEY ([EndedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CollectorRouteAssignments_CollectionRoutes_RouteId_TenantId] FOREIGN KEY ([RouteId], [TenantId]) REFERENCES [CollectionRoutes] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CollectorRouteAssignments_Collectors_CollectorId_TenantId] FOREIGN KEY ([CollectorId], [TenantId]) REFERENCES [Collectors] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CollectorRouteAssignments_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Collectors_TenantId_CollectorCode] ON [Collectors] ([TenantId], [CollectorCode]) WHERE [TenantId] IS NOT NULL AND [CollectorCode] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Collectors_TenantId_MobileNumber_Active] ON [Collectors] ([TenantId], [MobileNumber]) WHERE [IsActive] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Collectors_ApplicationUserId] ON [Collectors] ([ApplicationUserId]) WHERE [ApplicationUserId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_Collectors_TenantId_FullName] ON [Collectors] ([TenantId], [FullName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_Collectors_TenantId_Status_JoiningDate] ON [Collectors] ([TenantId], [IsActive], [JoiningDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_Collectors_TenantId_Village_FullName] ON [Collectors] ([TenantId], [Village], [FullName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_Collectors_ApplicationUserId_TenantId] ON [Collectors] ([ApplicationUserId], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_Collectors_CreatedBy_TenantId] ON [Collectors] ([CreatedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_Collectors_UpdatedBy_TenantId] ON [Collectors] ([UpdatedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_CollectionRoutes_TenantId_RouteCode] ON [CollectionRoutes] ([TenantId], [RouteCode]) WHERE [TenantId] IS NOT NULL AND [RouteCode] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_CollectionRoutes_TenantId_RouteName] ON [CollectionRoutes] ([TenantId], [RouteName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_CollectionRoutes_TenantId_Status_Name] ON [CollectionRoutes] ([TenantId], [IsActive], [RouteName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_CollectionRoutes_CreatedBy_TenantId] ON [CollectionRoutes] ([CreatedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_CollectionRoutes_UpdatedBy_TenantId] ON [CollectionRoutes] ([UpdatedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Villages_TenantId_Name_District_State] ON [Villages] ([TenantId], [VillageName], [District], [State]) WHERE [TenantId] IS NOT NULL AND [VillageName] IS NOT NULL AND [District] IS NOT NULL AND [State] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_Villages_TenantId_Status_Name] ON [Villages] ([TenantId], [IsActive], [VillageName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_Villages_CreatedBy_TenantId] ON [Villages] ([CreatedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_Villages_UpdatedBy_TenantId] ON [Villages] ([UpdatedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_Audit_Tenant_Entity_Timestamp] ON [OperationalAuditLogs] ([TenantId], [EntityType], [EntityId], [Timestamp]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_Audit_Tenant_PerformedBy_Timestamp] ON [OperationalAuditLogs] ([TenantId], [PerformedBy], [Timestamp]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_OperationalAuditLogs_PerformedBy_TenantId] ON [OperationalAuditLogs] ([PerformedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_RouteVillages_Active_Route_Village] ON [RouteVillages] ([TenantId], [RouteId], [VillageId]) WHERE [IsActive] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_RouteVillages_Active_StopOrder] ON [RouteVillages] ([TenantId], [RouteId], [StopOrder]) WHERE [IsActive] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_RouteVillages_RouteId_TenantId] ON [RouteVillages] ([RouteId], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_RouteVillages_VillageId_TenantId] ON [RouteVillages] ([VillageId], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_RouteVillages_CreatedBy_TenantId] ON [RouteVillages] ([CreatedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_RouteVillages_UpdatedBy_TenantId] ON [RouteVillages] ([UpdatedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_Assignments_Tenant_Collector_Shift_Dates] ON [CollectorRouteAssignments] ([TenantId], [CollectorId], [ShiftType], [EffectiveFrom], [EffectiveTo]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_Assignments_Tenant_Route_Shift_Status_Date] ON [CollectorRouteAssignments] ([TenantId], [RouteId], [ShiftType], [IsActive], [EffectiveFrom]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_CollectorRouteAssignments_CollectorId_TenantId] ON [CollectorRouteAssignments] ([CollectorId], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_CollectorRouteAssignments_RouteId_TenantId] ON [CollectorRouteAssignments] ([RouteId], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_CollectorRouteAssignments_CreatedBy_TenantId] ON [CollectorRouteAssignments] ([CreatedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    CREATE INDEX [IX_CollectorRouteAssignments_EndedBy_TenantId] ON [CollectorRouteAssignments] ([EndedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111120000_AddCollectorsRoutesAndAssignments'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261111120000_AddCollectorsRoutesAndAssignments', N'10.0.14');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130000_AddMilkCollections'
)
BEGIN
    ALTER TABLE [Farmers] ADD CONSTRAINT [AK_Farmers_Id_TenantId] UNIQUE ([Id], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130000_AddMilkCollections'
)
BEGIN
    CREATE TABLE [MilkCollections] (
        [Id] uniqueidentifier NOT NULL,
        [FarmerId] uniqueidentifier NOT NULL,
        [CollectorId] uniqueidentifier NULL,
        [RouteId] uniqueidentifier NULL,
        [CollectionDate] date NOT NULL,
        [CollectionTimeUtc] datetimeoffset NOT NULL,
        [ShiftType] nvarchar(24) NOT NULL,
        [MilkType] nvarchar(24) NOT NULL,
        [QuantityLitres] decimal(12,3) NOT NULL,
        [FatPercentage] decimal(5,2) NOT NULL,
        [SNFPercentage] decimal(5,2) NOT NULL,
        [RatePerLitre] decimal(18,4) NULL,
        [TotalAmount] decimal(18,2) NULL,
        [PricingStatus] nvarchar(24) NOT NULL,
        [CollectionStatus] nvarchar(24) NOT NULL,
        [SyncStatus] nvarchar(24) NOT NULL,
        [Latitude] decimal(9,6) NULL,
        [Longitude] decimal(9,6) NULL,
        [LocationAccuracyMeters] decimal(10,2) NULL,
        [LocationCapturedAtUtc] datetimeoffset NULL,
        [ClientEntryId] uniqueidentifier NOT NULL,
        [DeviceId] nvarchar(128) NULL,
        [ClientCreatedAtUtc] datetimeoffset NULL,
        [ServerReceivedAtUtc] datetimeoffset NOT NULL,
        [CreatedAtUtc] datetimeoffset NOT NULL,
        [UpdatedAtUtc] datetimeoffset NULL,
        [CreatedBy] nvarchar(450) NOT NULL,
        [UpdatedBy] nvarchar(450) NULL,
        [ReviewReasons] nvarchar(1000) NULL,
        [RowVersion] rowversion NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_MilkCollections] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_MilkCollections_Id_TenantId] UNIQUE ([Id], [TenantId]),
        CONSTRAINT [FK_MilkCollections_AspNetUsers_CreatedBy_TenantId] FOREIGN KEY ([CreatedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MilkCollections_AspNetUsers_UpdatedBy_TenantId] FOREIGN KEY ([UpdatedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MilkCollections_CollectionRoutes_RouteId_TenantId] FOREIGN KEY ([RouteId], [TenantId]) REFERENCES [CollectionRoutes] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MilkCollections_Collectors_CollectorId_TenantId] FOREIGN KEY ([CollectorId], [TenantId]) REFERENCES [Collectors] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MilkCollections_Farmers_FarmerId_TenantId] FOREIGN KEY ([FarmerId], [TenantId]) REFERENCES [Farmers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MilkCollections_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130000_AddMilkCollections'
)
BEGIN
    CREATE TABLE [TenantMilkCollectionSettings] (
        [TenantId] uniqueidentifier NOT NULL,
        [TimeZoneId] nvarchar(100) NOT NULL,
        [AllowedPastEntryDays] int NOT NULL,
        [AllowedFutureEntryDays] int NOT NULL,
        [MinimumFatPercentage] decimal(5,2) NOT NULL,
        [MaximumFatPercentage] decimal(5,2) NOT NULL,
        [ReviewMinimumFatPercentage] decimal(5,2) NOT NULL,
        [ReviewMaximumFatPercentage] decimal(5,2) NOT NULL,
        [MinimumSNFPercentage] decimal(5,2) NOT NULL,
        [MaximumSNFPercentage] decimal(5,2) NOT NULL,
        [ReviewMinimumSNFPercentage] decimal(5,2) NOT NULL,
        [ReviewMaximumSNFPercentage] decimal(5,2) NOT NULL,
        [ReviewAboveQuantityLitres] decimal(12,3) NULL,
        [UpdatedAtUtc] datetimeoffset NOT NULL,
        [UpdatedBy] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_TenantMilkCollectionSettings] PRIMARY KEY ([TenantId]),
        CONSTRAINT [FK_TenantMilkCollectionSettings_AspNetUsers_UpdatedBy_TenantId] FOREIGN KEY ([UpdatedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TenantMilkCollectionSettings_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130000_AddMilkCollections'
)
BEGIN
    CREATE INDEX [IX_MilkCollections_CollectorId_TenantId] ON [MilkCollections] ([CollectorId], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130000_AddMilkCollections'
)
BEGIN
    CREATE INDEX [IX_MilkCollections_CreatedBy_TenantId] ON [MilkCollections] ([CreatedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130000_AddMilkCollections'
)
BEGIN
    CREATE INDEX [IX_MilkCollections_FarmerId_TenantId] ON [MilkCollections] ([FarmerId], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130000_AddMilkCollections'
)
BEGIN
    CREATE INDEX [IX_MilkCollections_RouteId_TenantId] ON [MilkCollections] ([RouteId], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130000_AddMilkCollections'
)
BEGIN
    CREATE INDEX [IX_MilkCollections_Tenant_Collector_Date] ON [MilkCollections] ([TenantId], [CollectorId], [CollectionDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130000_AddMilkCollections'
)
BEGIN
    CREATE INDEX [IX_MilkCollections_Tenant_Date_Shift] ON [MilkCollections] ([TenantId], [CollectionDate], [ShiftType]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130000_AddMilkCollections'
)
BEGIN
    CREATE INDEX [IX_MilkCollections_Tenant_Farmer_Date] ON [MilkCollections] ([TenantId], [FarmerId], [CollectionDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130000_AddMilkCollections'
)
BEGIN
    CREATE INDEX [IX_MilkCollections_Tenant_Route_Date] ON [MilkCollections] ([TenantId], [RouteId], [CollectionDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130000_AddMilkCollections'
)
BEGIN
    CREATE INDEX [IX_MilkCollections_UpdatedBy_TenantId] ON [MilkCollections] ([UpdatedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130000_AddMilkCollections'
)
BEGIN
    CREATE UNIQUE INDEX [UX_MilkCollections_Tenant_ClientEntryId] ON [MilkCollections] ([TenantId], [ClientEntryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130000_AddMilkCollections'
)
BEGIN
    CREATE INDEX [IX_TenantMilkCollectionSettings_UpdatedBy_TenantId] ON [TenantMilkCollectionSettings] ([UpdatedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130000_AddMilkCollections'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261111130000_AddMilkCollections', N'10.0.14');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111140000_AddMilkCollectionCorrections'
)
BEGIN
    CREATE TABLE [MilkCollectionCorrections] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [MilkCollectionId] uniqueidentifier NOT NULL,
        [Reason] nvarchar(500) NOT NULL,
        [BeforeValuesJson] nvarchar(max) NOT NULL,
        [ProposedValuesJson] nvarchar(max) NOT NULL,
        [ExpectedCollectionRowVersion] varbinary(8) NOT NULL,
        [Status] nvarchar(24) NOT NULL,
        [RequestedBy] nvarchar(450) NOT NULL,
        [RequestedAtUtc] datetimeoffset NOT NULL,
        [ReviewedBy] nvarchar(450) NULL,
        [ReviewedAtUtc] datetimeoffset NULL,
        [ReviewNotes] nvarchar(500) NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_MilkCollectionCorrections] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MilkCollectionCorrections_AspNetUsers_RequestedBy_TenantId] FOREIGN KEY ([RequestedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MilkCollectionCorrections_AspNetUsers_ReviewedBy_TenantId] FOREIGN KEY ([ReviewedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MilkCollectionCorrections_MilkCollections_MilkCollectionId_TenantId] FOREIGN KEY ([MilkCollectionId], [TenantId]) REFERENCES [MilkCollections] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MilkCollectionCorrections_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111140000_AddMilkCollectionCorrections'
)
BEGIN
    CREATE INDEX [IX_MilkCollectionCorrections_MilkCollectionId_TenantId] ON [MilkCollectionCorrections] ([MilkCollectionId], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111140000_AddMilkCollectionCorrections'
)
BEGIN
    CREATE INDEX [IX_MilkCollectionCorrections_RequestedBy_TenantId] ON [MilkCollectionCorrections] ([RequestedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111140000_AddMilkCollectionCorrections'
)
BEGIN
    CREATE INDEX [IX_MilkCollectionCorrections_ReviewedBy_TenantId] ON [MilkCollectionCorrections] ([ReviewedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111140000_AddMilkCollectionCorrections'
)
BEGIN
    CREATE INDEX [IX_MilkCollectionCorrections_Tenant_Collection_Date] ON [MilkCollectionCorrections] ([TenantId], [MilkCollectionId], [RequestedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111140000_AddMilkCollectionCorrections'
)
BEGIN
    CREATE INDEX [IX_MilkCollectionCorrections_Tenant_Status_Date] ON [MilkCollectionCorrections] ([TenantId], [Status], [RequestedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111140000_AddMilkCollectionCorrections'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261111140000_AddMilkCollectionCorrections', N'10.0.14');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    ALTER TABLE [TenantMilkCollectionSettings] ADD [GpsPolicy] nvarchar(32) NOT NULL DEFAULT N'Optional';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    ALTER TABLE [TenantMilkCollectionSettings] ADD [GpsPolicyRevision] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    ALTER TABLE [TenantMilkCollectionSettings] ADD [GpsRetentionDays] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    ALTER TABLE [TenantMilkCollectionSettings] ADD [MaximumGpsAccuracyMeters] decimal(10,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    ALTER TABLE [MilkCollections] ADD [GpsPolicyRevision] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    ALTER TABLE [MilkCollections] ADD [LocationCaptureStatus] nvarchar(24) NOT NULL DEFAULT N'NotProvided';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    ALTER TABLE [MilkCollections] ADD [LocationRetentionDays] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    ALTER TABLE [MilkCollections] ADD [LocationScrubbedAtUtc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    UPDATE [MilkCollections] SET [LocationCaptureStatus] = N'Captured' WHERE [Latitude] IS NOT NULL AND [Longitude] IS NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    CREATE TABLE [MilkCollectionAdjustments] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [MilkCollectionId] uniqueidentifier NOT NULL,
        [Reason] nvarchar(500) NOT NULL,
        [OriginalValuesJson] nvarchar(max) NOT NULL,
        [ProposedValuesJson] nvarchar(max) NOT NULL,
        [ExpectedCollectionRowVersion] varbinary(8) NOT NULL,
        [Status] nvarchar(24) NOT NULL,
        [RequestedBy] nvarchar(450) NOT NULL,
        [RequestedAtUtc] datetimeoffset NOT NULL,
        [ReviewedBy] nvarchar(450) NULL,
        [ReviewedAtUtc] datetimeoffset NULL,
        [ReviewNotes] nvarchar(500) NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_MilkCollectionAdjustments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MilkCollectionAdjustments_AspNetUsers_RequestedBy_TenantId] FOREIGN KEY ([RequestedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MilkCollectionAdjustments_AspNetUsers_ReviewedBy_TenantId] FOREIGN KEY ([ReviewedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MilkCollectionAdjustments_MilkCollections_MilkCollectionId_TenantId] FOREIGN KEY ([MilkCollectionId], [TenantId]) REFERENCES [MilkCollections] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MilkCollectionAdjustments_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    CREATE TABLE [MilkCollectionLocationScrubAudits] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [MilkCollectionId] uniqueidentifier NOT NULL,
        [ScrubbedAtUtc] datetimeoffset NOT NULL,
        [RetentionDays] int NOT NULL,
        CONSTRAINT [PK_MilkCollectionLocationScrubAudits] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MilkCollectionLocationScrubAudits_MilkCollections_MilkCollectionId_TenantId] FOREIGN KEY ([MilkCollectionId], [TenantId]) REFERENCES [MilkCollections] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MilkCollectionLocationScrubAudits_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    CREATE TABLE [TenantUserPermissionGrants] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [UserId] nvarchar(450) NOT NULL,
        [Permission] nvarchar(40) NOT NULL,
        [GrantedAtUtc] datetimeoffset NOT NULL,
        [GrantedBy] nvarchar(450) NOT NULL,
        [RevokedAtUtc] datetimeoffset NULL,
        [RevokedBy] nvarchar(450) NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_TenantUserPermissionGrants] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TenantUserPermissionGrants_AspNetUsers_GrantedBy_TenantId] FOREIGN KEY ([GrantedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TenantUserPermissionGrants_AspNetUsers_RevokedBy_TenantId] FOREIGN KEY ([RevokedBy], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TenantUserPermissionGrants_AspNetUsers_UserId_TenantId] FOREIGN KEY ([UserId], [TenantId]) REFERENCES [AspNetUsers] ([Id], [TenantId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TenantUserPermissionGrants_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    CREATE INDEX [IX_MilkCollectionAdjustments_MilkCollectionId_TenantId] ON [MilkCollectionAdjustments] ([MilkCollectionId], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    CREATE INDEX [IX_MilkCollectionAdjustments_RequestedBy_TenantId] ON [MilkCollectionAdjustments] ([RequestedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    CREATE INDEX [IX_MilkCollectionAdjustments_ReviewedBy_TenantId] ON [MilkCollectionAdjustments] ([ReviewedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    CREATE INDEX [IX_MilkCollectionAdjustments_TenantId_MilkCollectionId_RequestedAtUtc] ON [MilkCollectionAdjustments] ([TenantId], [MilkCollectionId], [RequestedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    CREATE INDEX [IX_MilkCollectionAdjustments_TenantId_Status_RequestedAtUtc] ON [MilkCollectionAdjustments] ([TenantId], [Status], [RequestedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    CREATE INDEX [IX_MilkCollectionLocationScrubAudits_MilkCollectionId_TenantId] ON [MilkCollectionLocationScrubAudits] ([MilkCollectionId], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MilkCollectionLocationScrubAudits_TenantId_MilkCollectionId_ScrubbedAtUtc] ON [MilkCollectionLocationScrubAudits] ([TenantId], [MilkCollectionId], [ScrubbedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    CREATE INDEX [IX_TenantUserPermissionGrants_GrantedBy_TenantId] ON [TenantUserPermissionGrants] ([GrantedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    CREATE INDEX [IX_TenantUserPermissionGrants_RevokedBy_TenantId] ON [TenantUserPermissionGrants] ([RevokedBy], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    CREATE INDEX [IX_TenantUserPermissionGrants_UserId_TenantId] ON [TenantUserPermissionGrants] ([UserId], [TenantId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_TenantPermissionGrant_Active] ON [TenantUserPermissionGrants] ([TenantId], [UserId], [Permission]) WHERE [RevokedAtUtc] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261111150000_HardenMilkCollectionGpsPermissionsAndAdjustments', N'10.0.14');
END;

COMMIT;
GO

