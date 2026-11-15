using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSaasSubscriptionBillingModule18 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Tenants",
                type: "varbinary(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<bool>(
                name: "SubscriptionEnforcementEnabled",
                table: "Tenants",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "TaxRegistrationNumber",
                table: "Tenants",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GatewayWebhookEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Gateway = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    EventId = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    GatewayOrderId = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    GatewayPaymentId = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    GatewayRefundId = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    State = table.Column<int>(type: "int", nullable: false),
                    PayloadSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    FailureSummary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ProcessedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GatewayWebhookEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PaymentReconciliationRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Gateway = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ReconciliationKey = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GatewayOrderId = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    GatewayPaymentId = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Result = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReconciledAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentReconciliationRecords", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SaasAuditLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaasAuditLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SaasPlatformSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TrialDays = table.Column<int>(type: "int", nullable: false),
                    GracePeriodDays = table.Column<int>(type: "int", nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    TaxCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    SellerName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    SellerTaxRegistration = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    SellerAddress = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SellerState = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    RegistrationEnabled = table.Column<bool>(type: "bit", nullable: false),
                    CheckoutEnabled = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "varbinary(8)", maxLength: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaasPlatformSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SaasTaxConfigurations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TaxCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ComponentCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    RatePercent = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    EffectiveFromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EffectiveToUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    LegalReference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaasTaxConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionCoupons",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DiscountType = table.Column<int>(type: "int", nullable: false),
                    DiscountValue = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    StartsAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndsAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    MaxRedemptions = table.Column<int>(type: "int", nullable: true),
                    RedeemedCount = table.Column<int>(type: "int", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "varbinary(8)", maxLength: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionCoupons", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionPlans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "varbinary(8)", maxLength: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionPlans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TenantProvisioningRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    DairyName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    TenantCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    OwnerName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    OwnerEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    NormalizedOwnerEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    MobileNumber = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    NormalizedMobileNumber = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Village = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    District = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    State = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    EmailVerificationHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    MobileVerificationHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    VerificationAttempts = table.Column<int>(type: "int", nullable: false),
                    VerificationExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EmailVerifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    MobileVerifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerUserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ProvisionedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "varbinary(8)", maxLength: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantProvisioningRequests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TenantUsageCounters",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LimitCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    CurrentValue = table.Column<long>(type: "bigint", nullable: false),
                    LimitValue = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "varbinary(8)", maxLength: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantUsageCounters", x => new { x.TenantId, x.LimitCode });
                    table.ForeignKey(
                        name: "FK_TenantUsageCounters_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TrialEligibilityRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    SubjectHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ProvisioningRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Eligible = table.Column<bool>(type: "bit", nullable: false),
                    CheckedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrialEligibilityRecords", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionPlanVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    EffectiveFromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EffectiveToUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "varbinary(8)", maxLength: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionPlanVersions", x => x.Id);
                    table.UniqueConstraint("AK_SubscriptionPlanVersions_Id_PlanId", x => new { x.Id, x.PlanId });
                    table.ForeignKey(
                        name: "FK_SubscriptionPlanVersions_SubscriptionPlans_PlanId",
                        column: x => x.PlanId,
                        principalTable: "SubscriptionPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantProvisioningHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProvisioningRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Action = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantProvisioningHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantProvisioningHistories_TenantProvisioningRequests_ProvisioningRequestId",
                        column: x => x.ProvisioningRequestId,
                        principalTable: "TenantProvisioningRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionPlanFeatures",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FeatureCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionPlanFeatures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SubscriptionPlanFeatures_SubscriptionPlanVersions_PlanVersionId",
                        column: x => x.PlanVersionId,
                        principalTable: "SubscriptionPlanVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionPlanLimits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LimitCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    LimitValue = table.Column<long>(type: "bigint", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionPlanLimits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SubscriptionPlanLimits_SubscriptionPlanVersions_PlanVersionId",
                        column: x => x.PlanVersionId,
                        principalTable: "SubscriptionPlanVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionPlanPrices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Interval = table.Column<int>(type: "int", nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    EffectiveFromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EffectiveToUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionPlanPrices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SubscriptionPlanPrices_SubscriptionPlanVersions_PlanVersionId",
                        column: x => x.PlanVersionId,
                        principalTable: "SubscriptionPlanVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantTrials",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrialStartAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TrialEndAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Converted = table.Column<bool>(type: "bit", nullable: false),
                    ConvertedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastReminderAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "varbinary(8)", maxLength: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantTrials", x => x.Id);
                    table.UniqueConstraint("AK_TenantTrials_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_TenantTrials_SubscriptionPlanVersions_PlanVersionId",
                        column: x => x.PlanVersionId,
                        principalTable: "SubscriptionPlanVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantTrials_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantSubscriptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantTrialId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    State = table.Column<int>(type: "int", nullable: false),
                    BillingInterval = table.Column<int>(type: "int", nullable: true),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    PriceSnapshot = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CurrentPeriodStartAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CurrentPeriodEndAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    NextBillingAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    GraceEndsAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CancelAtPeriodEnd = table.Column<bool>(type: "bit", nullable: false),
                    CancellationRequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CancelledAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SuspendedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReactivatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastRenewalReminderAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PendingPlanVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PendingBillingInterval = table.Column<int>(type: "int", nullable: true),
                    PendingChangeEffectiveAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CancellationReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsLegacyBillingExempt = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "varbinary(8)", maxLength: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantSubscriptions", x => x.Id);
                    table.UniqueConstraint("AK_TenantSubscriptions_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_TenantSubscriptions_SubscriptionPlanVersions_PlanVersionId",
                        column: x => x.PlanVersionId,
                        principalTable: "SubscriptionPlanVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantSubscriptions_TenantTrials_TenantTrialId_TenantId",
                        columns: x => new { x.TenantTrialId, x.TenantId },
                        principalTable: "TenantTrials",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantSubscriptions_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TrialExtensionHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantTrialId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousEndAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    NewEndAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ApprovedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrialExtensionHistories", x => x.Id);
                    table.UniqueConstraint("AK_TrialExtensionHistories_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_TrialExtensionHistories_TenantTrials_TenantTrialId_TenantId",
                        columns: x => new { x.TenantTrialId, x.TenantId },
                        principalTable: "TenantTrials",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionBillingCycles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PeriodStartAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PeriodEndAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DueAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PaymentVerified = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionBillingCycles", x => x.Id);
                    table.UniqueConstraint("AK_SubscriptionBillingCycles_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_SubscriptionBillingCycles_TenantSubscriptions_SubscriptionId_TenantId",
                        columns: x => new { x.SubscriptionId, x.TenantId },
                        principalTable: "TenantSubscriptions",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionInvoices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BillingCycleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InvoiceNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    State = table.Column<int>(type: "int", nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Subtotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaidAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    BilledToNameSnapshot = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    BilledToEmailSnapshot = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    TaxRegistrationSnapshot = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    AddressSnapshot = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SellerNameSnapshot = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    SellerTaxRegistrationSnapshot = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    SellerAddressSnapshot = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IssuedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DueAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PaidAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "varbinary(8)", maxLength: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionInvoices", x => x.Id);
                    table.UniqueConstraint("AK_SubscriptionInvoices_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_SubscriptionInvoices_TenantSubscriptions_SubscriptionId_TenantId",
                        columns: x => new { x.SubscriptionId, x.TenantId },
                        principalTable: "TenantSubscriptions",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantEntitlementSnapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FeatureSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    LimitSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EffectiveFromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EffectiveToUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Source = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    OverrideReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantEntitlementSnapshots", x => x.Id);
                    table.UniqueConstraint("AK_TenantEntitlementSnapshots_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_TenantEntitlementSnapshots_TenantSubscriptions_SubscriptionId_TenantId",
                        columns: x => new { x.SubscriptionId, x.TenantId },
                        principalTable: "TenantSubscriptions",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionCouponRedemptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CouponId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RedeemedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionCouponRedemptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SubscriptionCouponRedemptions_SubscriptionCoupons_CouponId",
                        column: x => x.CouponId,
                        principalTable: "SubscriptionCoupons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubscriptionCouponRedemptions_SubscriptionInvoices_InvoiceId_TenantId",
                        columns: x => new { x.InvoiceId, x.TenantId },
                        principalTable: "SubscriptionInvoices",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubscriptionCouponRedemptions_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionInvoiceLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(240)", maxLength: 240, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    LineAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PlanSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionInvoiceLines", x => x.Id);
                    table.UniqueConstraint("AK_SubscriptionInvoiceLines_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_SubscriptionInvoiceLines_SubscriptionInvoices_InvoiceId_TenantId",
                        columns: x => new { x.InvoiceId, x.TenantId },
                        principalTable: "SubscriptionInvoices",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionPayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Gateway = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    GatewayOrderId = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    GatewayPaymentId = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    State = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    FailureCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CapturedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "varbinary(8)", maxLength: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionPayments", x => x.Id);
                    table.UniqueConstraint("AK_SubscriptionPayments_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_SubscriptionPayments_SubscriptionInvoices_InvoiceId_TenantId",
                        columns: x => new { x.InvoiceId, x.TenantId },
                        principalTable: "SubscriptionInvoices",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubscriptionPayments_TenantSubscriptions_SubscriptionId_TenantId",
                        columns: x => new { x.SubscriptionId, x.TenantId },
                        principalTable: "TenantSubscriptions",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionInvoiceTaxComponents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ComponentCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    RatePercent = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    TaxableAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionInvoiceTaxComponents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SubscriptionInvoiceTaxComponents_SubscriptionInvoiceLines_InvoiceLineId_TenantId",
                        columns: x => new { x.InvoiceLineId, x.TenantId },
                        principalTable: "SubscriptionInvoiceLines",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionRefunds",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionPaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    State = table.Column<int>(type: "int", nullable: false),
                    GatewayRefundId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RequestedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ApprovedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionRefunds", x => x.Id);
                    table.UniqueConstraint("AK_SubscriptionRefunds_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_SubscriptionRefunds_SubscriptionPayments_SubscriptionPaymentId_TenantId",
                        columns: x => new { x.SubscriptionPaymentId, x.TenantId },
                        principalTable: "SubscriptionPayments",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionCreditNotes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RefundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreditNoteNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    IssuedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IssuedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionCreditNotes", x => x.Id);
                    table.UniqueConstraint("AK_SubscriptionCreditNotes_Id_TenantId", x => new { x.Id, x.TenantId });
                    table.ForeignKey(
                        name: "FK_SubscriptionCreditNotes_SubscriptionInvoices_InvoiceId_TenantId",
                        columns: x => new { x.InvoiceId, x.TenantId },
                        principalTable: "SubscriptionInvoices",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubscriptionCreditNotes_SubscriptionRefunds_RefundId_TenantId",
                        columns: x => new { x.RefundId, x.TenantId },
                        principalTable: "SubscriptionRefunds",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "SaasPlatformSettings",
                columns: new[] { "Id", "CheckoutEnabled", "CurrencyCode", "GracePeriodDays", "RegistrationEnabled", "RowVersion", "SellerAddress", "SellerName", "SellerState", "SellerTaxRegistration", "TaxCode", "TrialDays", "UpdatedAtUtc", "UpdatedByUserId" },
                values: new object[] { 1, false, "INR", 7, false, new byte[0], null, "", null, null, null, 14, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System" });

            migrationBuilder.InsertData(
                table: "SubscriptionPlans",
                columns: new[] { "Id", "Code", "CreatedAtUtc", "Description", "DisplayName", "DisplayOrder", "IsEnabled", "RowVersion" },
                values: new object[,]
                {
                    { new Guid("18000000-0000-0000-0000-000000000001"), "BASIC", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Basic", 1, true, new byte[0] },
                    { new Guid("18000000-0000-0000-0000-000000000002"), "STANDARD", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Standard", 2, true, new byte[0] },
                    { new Guid("18000000-0000-0000-0000-000000000003"), "PREMIUM", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Premium", 3, true, new byte[0] }
                });

            migrationBuilder.CreateIndex(
                name: "IX_GatewayWebhookEvents_Gateway_EventId",
                table: "GatewayWebhookEvents",
                columns: new[] { "Gateway", "EventId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GatewayWebhookEvents_State_ReceivedAtUtc",
                table: "GatewayWebhookEvents",
                columns: new[] { "State", "ReceivedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentReconciliationRecords_Gateway_GatewayPaymentId",
                table: "PaymentReconciliationRecords",
                columns: new[] { "Gateway", "GatewayPaymentId" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentReconciliationRecords_Gateway_ReconciliationKey",
                table: "PaymentReconciliationRecords",
                columns: new[] { "Gateway", "ReconciliationKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SaasAuditLogs_TenantId_OccurredAtUtc",
                table: "SaasAuditLogs",
                columns: new[] { "TenantId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SaasTaxConfigurations_TaxCode_ComponentCode_EffectiveFromUtc",
                table: "SaasTaxConfigurations",
                columns: new[] { "TaxCode", "ComponentCode", "EffectiveFromUtc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionBillingCycles_SubscriptionId_TenantId",
                table: "SubscriptionBillingCycles",
                columns: new[] { "SubscriptionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionBillingCycles_TenantId_IdempotencyKey",
                table: "SubscriptionBillingCycles",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionBillingCycles_TenantId_SubscriptionId_PeriodStartAtUtc",
                table: "SubscriptionBillingCycles",
                columns: new[] { "TenantId", "SubscriptionId", "PeriodStartAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionCouponRedemptions_CouponId",
                table: "SubscriptionCouponRedemptions",
                column: "CouponId");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionCouponRedemptions_InvoiceId_TenantId",
                table: "SubscriptionCouponRedemptions",
                columns: new[] { "InvoiceId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionCouponRedemptions_TenantId_CouponId",
                table: "SubscriptionCouponRedemptions",
                columns: new[] { "TenantId", "CouponId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionCoupons_Code",
                table: "SubscriptionCoupons",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionCreditNotes_InvoiceId_TenantId",
                table: "SubscriptionCreditNotes",
                columns: new[] { "InvoiceId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionCreditNotes_RefundId_TenantId",
                table: "SubscriptionCreditNotes",
                columns: new[] { "RefundId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionCreditNotes_TenantId_CreditNoteNumber",
                table: "SubscriptionCreditNotes",
                columns: new[] { "TenantId", "CreditNoteNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionCreditNotes_TenantId_RefundId",
                table: "SubscriptionCreditNotes",
                columns: new[] { "TenantId", "RefundId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionInvoiceLines_InvoiceId_TenantId",
                table: "SubscriptionInvoiceLines",
                columns: new[] { "InvoiceId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionInvoices_SubscriptionId_TenantId",
                table: "SubscriptionInvoices",
                columns: new[] { "SubscriptionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionInvoices_TenantId_InvoiceNumber",
                table: "SubscriptionInvoices",
                columns: new[] { "TenantId", "InvoiceNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionInvoices_TenantId_SubscriptionId_IssuedAtUtc",
                table: "SubscriptionInvoices",
                columns: new[] { "TenantId", "SubscriptionId", "IssuedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionInvoiceTaxComponents_InvoiceLineId_TenantId",
                table: "SubscriptionInvoiceTaxComponents",
                columns: new[] { "InvoiceLineId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionInvoiceTaxComponents_TenantId_InvoiceLineId_ComponentCode",
                table: "SubscriptionInvoiceTaxComponents",
                columns: new[] { "TenantId", "InvoiceLineId", "ComponentCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPayments_Gateway_GatewayOrderId",
                table: "SubscriptionPayments",
                columns: new[] { "Gateway", "GatewayOrderId" },
                unique: true,
                filter: "[GatewayOrderId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPayments_Gateway_GatewayPaymentId",
                table: "SubscriptionPayments",
                columns: new[] { "Gateway", "GatewayPaymentId" },
                unique: true,
                filter: "[GatewayPaymentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPayments_InvoiceId_TenantId",
                table: "SubscriptionPayments",
                columns: new[] { "InvoiceId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPayments_SubscriptionId_TenantId",
                table: "SubscriptionPayments",
                columns: new[] { "SubscriptionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPayments_TenantId_IdempotencyKey",
                table: "SubscriptionPayments",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlanFeatures_PlanVersionId_FeatureCode",
                table: "SubscriptionPlanFeatures",
                columns: new[] { "PlanVersionId", "FeatureCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlanLimits_PlanVersionId_LimitCode",
                table: "SubscriptionPlanLimits",
                columns: new[] { "PlanVersionId", "LimitCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlanPrices_PlanVersionId_Interval_EffectiveFromUtc",
                table: "SubscriptionPlanPrices",
                columns: new[] { "PlanVersionId", "Interval", "EffectiveFromUtc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlans_Code",
                table: "SubscriptionPlans",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlanVersions_PlanId_VersionNumber",
                table: "SubscriptionPlanVersions",
                columns: new[] { "PlanId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionRefunds_SubscriptionPaymentId_TenantId",
                table: "SubscriptionRefunds",
                columns: new[] { "SubscriptionPaymentId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionRefunds_TenantId_IdempotencyKey",
                table: "SubscriptionRefunds",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionRefunds_TenantId_SubscriptionPaymentId_State",
                table: "SubscriptionRefunds",
                columns: new[] { "TenantId", "SubscriptionPaymentId", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantEntitlementSnapshots_SubscriptionId_TenantId",
                table: "TenantEntitlementSnapshots",
                columns: new[] { "SubscriptionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantEntitlementSnapshots_TenantId_SubscriptionId_EffectiveFromUtc",
                table: "TenantEntitlementSnapshots",
                columns: new[] { "TenantId", "SubscriptionId", "EffectiveFromUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantProvisioningHistories_ProvisioningRequestId_OccurredAtUtc",
                table: "TenantProvisioningHistories",
                columns: new[] { "ProvisioningRequestId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantProvisioningRequests_IdempotencyKey",
                table: "TenantProvisioningRequests",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantProvisioningRequests_NormalizedMobileNumber_Status",
                table: "TenantProvisioningRequests",
                columns: new[] { "NormalizedMobileNumber", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantProvisioningRequests_NormalizedOwnerEmail_Status",
                table: "TenantProvisioningRequests",
                columns: new[] { "NormalizedOwnerEmail", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_PlanVersionId",
                table: "TenantSubscriptions",
                column: "PlanVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_TenantId",
                table: "TenantSubscriptions",
                column: "TenantId",
                unique: true,
                filter: "[State] IN (0, 1, 2, 3, 4)");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_TenantTrialId_TenantId",
                table: "TenantSubscriptions",
                columns: new[] { "TenantTrialId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantTrials_PlanVersionId",
                table: "TenantTrials",
                column: "PlanVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantTrials_TenantId",
                table: "TenantTrials",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TrialEligibilityRecords_ProvisioningRequestId",
                table: "TrialEligibilityRecords",
                column: "ProvisioningRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_TrialEligibilityRecords_SubjectType_SubjectHash",
                table: "TrialEligibilityRecords",
                columns: new[] { "SubjectType", "SubjectHash" });

            migrationBuilder.CreateIndex(
                name: "IX_TrialExtensionHistories_TenantId_TenantTrialId_CreatedAtUtc",
                table: "TrialExtensionHistories",
                columns: new[] { "TenantId", "TenantTrialId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TrialExtensionHistories_TenantTrialId_TenantId",
                table: "TrialExtensionHistories",
                columns: new[] { "TenantTrialId", "TenantId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GatewayWebhookEvents");

            migrationBuilder.DropTable(
                name: "PaymentReconciliationRecords");

            migrationBuilder.DropTable(
                name: "SaasAuditLogs");

            migrationBuilder.DropTable(
                name: "SaasPlatformSettings");

            migrationBuilder.DropTable(
                name: "SaasTaxConfigurations");

            migrationBuilder.DropTable(
                name: "SubscriptionBillingCycles");

            migrationBuilder.DropTable(
                name: "SubscriptionCouponRedemptions");

            migrationBuilder.DropTable(
                name: "SubscriptionCreditNotes");

            migrationBuilder.DropTable(
                name: "SubscriptionInvoiceTaxComponents");

            migrationBuilder.DropTable(
                name: "SubscriptionPlanFeatures");

            migrationBuilder.DropTable(
                name: "SubscriptionPlanLimits");

            migrationBuilder.DropTable(
                name: "SubscriptionPlanPrices");

            migrationBuilder.DropTable(
                name: "TenantEntitlementSnapshots");

            migrationBuilder.DropTable(
                name: "TenantProvisioningHistories");

            migrationBuilder.DropTable(
                name: "TenantUsageCounters");

            migrationBuilder.DropTable(
                name: "TrialEligibilityRecords");

            migrationBuilder.DropTable(
                name: "TrialExtensionHistories");

            migrationBuilder.DropTable(
                name: "SubscriptionCoupons");

            migrationBuilder.DropTable(
                name: "SubscriptionRefunds");

            migrationBuilder.DropTable(
                name: "SubscriptionInvoiceLines");

            migrationBuilder.DropTable(
                name: "TenantProvisioningRequests");

            migrationBuilder.DropTable(
                name: "SubscriptionPayments");

            migrationBuilder.DropTable(
                name: "SubscriptionInvoices");

            migrationBuilder.DropTable(
                name: "TenantSubscriptions");

            migrationBuilder.DropTable(
                name: "TenantTrials");

            migrationBuilder.DropTable(
                name: "SubscriptionPlanVersions");

            migrationBuilder.DropTable(
                name: "SubscriptionPlans");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "SubscriptionEnforcementEnabled",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "TaxRegistrationNumber",
                table: "Tenants");
        }
    }
}
