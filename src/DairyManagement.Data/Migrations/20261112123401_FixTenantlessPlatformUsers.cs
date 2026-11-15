using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DairyManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class FixTenantlessPlatformUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CollectionRoutes_AspNetUsers_CreatedBy_TenantId",
                table: "CollectionRoutes");

            migrationBuilder.DropForeignKey(
                name: "FK_CollectionRoutes_AspNetUsers_UpdatedBy_TenantId",
                table: "CollectionRoutes");

            migrationBuilder.DropForeignKey(
                name: "FK_CollectorRouteAssignments_AspNetUsers_CreatedBy_TenantId",
                table: "CollectorRouteAssignments");

            migrationBuilder.DropForeignKey(
                name: "FK_CollectorRouteAssignments_AspNetUsers_EndedBy_TenantId",
                table: "CollectorRouteAssignments");

            migrationBuilder.DropForeignKey(
                name: "FK_Collectors_AspNetUsers_ApplicationUserId_TenantId",
                table: "Collectors");

            migrationBuilder.DropForeignKey(
                name: "FK_Collectors_AspNetUsers_CreatedBy_TenantId",
                table: "Collectors");

            migrationBuilder.DropForeignKey(
                name: "FK_Collectors_AspNetUsers_UpdatedBy_TenantId",
                table: "Collectors");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvanceDisbursements_AspNetUsers_ConfirmedBy_TenantId",
                table: "FarmerAdvanceDisbursements");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvanceRecoveries_AspNetUsers_CreatedBy_TenantId",
                table: "FarmerAdvanceRecoveries");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvanceRecoveryPlans_AspNetUsers_CreatedBy_TenantId",
                table: "FarmerAdvanceRecoveryPlans");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvanceReversalRequests_AspNetUsers_RequestedBy_TenantId",
                table: "FarmerAdvanceReversalRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvanceReversalRequests_AspNetUsers_ReviewedBy_TenantId",
                table: "FarmerAdvanceReversalRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvances_AspNetUsers_ApprovedBy_TenantId",
                table: "FarmerAdvances");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvances_AspNetUsers_CancelledBy_TenantId",
                table: "FarmerAdvances");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvances_AspNetUsers_CreatedBy_TenantId",
                table: "FarmerAdvances");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvances_AspNetUsers_RejectedBy_TenantId",
                table: "FarmerAdvances");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerLedgerEntries_AspNetUsers_PostedBy_TenantId",
                table: "FarmerLedgerEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerPaymentAdjustments_AspNetUsers_RequestedBy_TenantId",
                table: "FarmerPaymentAdjustments");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerPaymentAdjustments_AspNetUsers_ReviewedBy_TenantId",
                table: "FarmerPaymentAdjustments");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerPayments_AspNetUsers_RecordedBy_TenantId",
                table: "FarmerPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerSettlementAddenda_AspNetUsers_RequestedBy_TenantId",
                table: "FarmerSettlementAddenda");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerSettlementAddenda_AspNetUsers_ReviewedBy_TenantId",
                table: "FarmerSettlementAddenda");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerSettlementReversals_AspNetUsers_RequestedBy_TenantId",
                table: "FarmerSettlementReversals");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerSettlementReversals_AspNetUsers_ReviewedBy_TenantId",
                table: "FarmerSettlementReversals");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerSettlements_AspNetUsers_CreatedBy_TenantId",
                table: "FarmerSettlements");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerSettlements_AspNetUsers_FinalizedBy_TenantId",
                table: "FarmerSettlements");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerSettlements_AspNetUsers_UpdatedBy_TenantId",
                table: "FarmerSettlements");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryCategories_AspNetUsers_CreatedBy_TenantId",
                table: "InventoryCategories");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryProducts_AspNetUsers_CreatedBy_TenantId",
                table: "InventoryProducts");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryProducts_AspNetUsers_UpdatedBy_TenantId",
                table: "InventoryProducts");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryPurchaseReturns_AspNetUsers_CreatedBy_TenantId",
                table: "InventoryPurchaseReturns");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryPurchases_AspNetUsers_CreatedBy_TenantId",
                table: "InventoryPurchases");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryPurchases_AspNetUsers_PostedBy_TenantId",
                table: "InventoryPurchases");

            migrationBuilder.DropForeignKey(
                name: "FK_InventorySales_AspNetUsers_CreatedBy_TenantId",
                table: "InventorySales");

            migrationBuilder.DropForeignKey(
                name: "FK_InventorySales_AspNetUsers_PostedBy_TenantId",
                table: "InventorySales");

            migrationBuilder.DropForeignKey(
                name: "FK_InventorySalesReturns_AspNetUsers_CreatedBy_TenantId",
                table: "InventorySalesReturns");

            migrationBuilder.DropForeignKey(
                name: "FK_InventorySuppliers_AspNetUsers_CreatedBy_TenantId",
                table: "InventorySuppliers");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkAdulterationTests_AspNetUsers_TestedBy_TenantId",
                table: "MilkAdulterationTests");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkCollectionAdjustments_AspNetUsers_RequestedBy_TenantId",
                table: "MilkCollectionAdjustments");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkCollectionAdjustments_AspNetUsers_ReviewedBy_TenantId",
                table: "MilkCollectionAdjustments");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkCollectionCorrections_AspNetUsers_RequestedBy_TenantId",
                table: "MilkCollectionCorrections");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkCollectionCorrections_AspNetUsers_ReviewedBy_TenantId",
                table: "MilkCollectionCorrections");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkCollections_AspNetUsers_CreatedBy_TenantId",
                table: "MilkCollections");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkCollections_AspNetUsers_UpdatedBy_TenantId",
                table: "MilkCollections");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkPricingHistories_AspNetUsers_CalculatedBy_TenantId",
                table: "MilkPricingHistories");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualityDecisions_AspNetUsers_DecidedBy_TenantId",
                table: "MilkQualityDecisions");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualityPriceSegments_AspNetUsers_CalculatedBy_TenantId",
                table: "MilkQualityPriceSegments");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualityRetestHistories_AspNetUsers_PerformedBy_TenantId",
                table: "MilkQualityRetestHistories");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualityRetestRequests_AspNetUsers_RequestedBy_TenantId",
                table: "MilkQualityRetestRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualityRetestRequests_AspNetUsers_ReviewedBy_TenantId",
                table: "MilkQualityRetestRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualitySamples_AspNetUsers_CollectedBy_TenantId",
                table: "MilkQualitySamples");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualitySamples_AspNetUsers_CreatedBy_TenantId",
                table: "MilkQualitySamples");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualityStandards_AspNetUsers_ApprovedBy_TenantId",
                table: "MilkQualityStandards");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualityStandards_AspNetUsers_CreatedBy_TenantId",
                table: "MilkQualityStandards");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualityTestAttempts_AspNetUsers_TestedBy_TenantId",
                table: "MilkQualityTestAttempts");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkRateCharts_AspNetUsers_ActivatedBy_TenantId",
                table: "MilkRateCharts");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkRateCharts_AspNetUsers_ApprovedBy_TenantId",
                table: "MilkRateCharts");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkRateCharts_AspNetUsers_CreatedBy_TenantId",
                table: "MilkRateCharts");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkRateCharts_AspNetUsers_UpdatedBy_TenantId",
                table: "MilkRateCharts");

            migrationBuilder.DropForeignKey(
                name: "FK_OperationalAuditLogs_AspNetUsers_PerformedBy_TenantId",
                table: "OperationalAuditLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_RouteVillages_AspNetUsers_CreatedBy_TenantId",
                table: "RouteVillages");

            migrationBuilder.DropForeignKey(
                name: "FK_RouteVillages_AspNetUsers_UpdatedBy_TenantId",
                table: "RouteVillages");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantMilkCollectionSettings_AspNetUsers_UpdatedBy_TenantId",
                table: "TenantMilkCollectionSettings");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantMilkPricingSettings_AspNetUsers_UpdatedBy_TenantId",
                table: "TenantMilkPricingSettings");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantQualityConfigurations_AspNetUsers_CreatedBy_TenantId",
                table: "TenantQualityConfigurations");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantUserPermissionGrants_AspNetUsers_GrantedBy_TenantId",
                table: "TenantUserPermissionGrants");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantUserPermissionGrants_AspNetUsers_RevokedBy_TenantId",
                table: "TenantUserPermissionGrants");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantUserPermissionGrants_AspNetUsers_UserId_TenantId",
                table: "TenantUserPermissionGrants");

            migrationBuilder.DropForeignKey(
                name: "FK_Villages_AspNetUsers_CreatedBy_TenantId",
                table: "Villages");

            migrationBuilder.DropForeignKey(
                name: "FK_Villages_AspNetUsers_UpdatedBy_TenantId",
                table: "Villages");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_AspNetUsers_Id_TenantId",
                table: "AspNetUsers");

            migrationBuilder.AlterColumn<Guid>(
                name: "TenantId",
                table: "AspNetUsers",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AddColumn<Guid>(
                name: "TenantMembershipKey",
                table: "AspNetUsers",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.Sql("UPDATE [AspNetUsers] SET [TenantMembershipKey] = [TenantId] WHERE [TenantId] IS NOT NULL;");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_AspNetUsers_Id_TenantMembershipKey",
                table: "AspNetUsers",
                columns: new[] { "Id", "TenantMembershipKey" });

            migrationBuilder.AddForeignKey(
                name: "FK_CollectionRoutes_AspNetUsers_CreatedBy_TenantId",
                table: "CollectionRoutes",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CollectionRoutes_AspNetUsers_UpdatedBy_TenantId",
                table: "CollectionRoutes",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CollectorRouteAssignments_AspNetUsers_CreatedBy_TenantId",
                table: "CollectorRouteAssignments",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CollectorRouteAssignments_AspNetUsers_EndedBy_TenantId",
                table: "CollectorRouteAssignments",
                columns: new[] { "EndedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Collectors_AspNetUsers_ApplicationUserId_TenantId",
                table: "Collectors",
                columns: new[] { "ApplicationUserId", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Collectors_AspNetUsers_CreatedBy_TenantId",
                table: "Collectors",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Collectors_AspNetUsers_UpdatedBy_TenantId",
                table: "Collectors",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvanceDisbursements_AspNetUsers_ConfirmedBy_TenantId",
                table: "FarmerAdvanceDisbursements",
                columns: new[] { "ConfirmedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvanceRecoveries_AspNetUsers_CreatedBy_TenantId",
                table: "FarmerAdvanceRecoveries",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvanceRecoveryPlans_AspNetUsers_CreatedBy_TenantId",
                table: "FarmerAdvanceRecoveryPlans",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvanceReversalRequests_AspNetUsers_RequestedBy_TenantId",
                table: "FarmerAdvanceReversalRequests",
                columns: new[] { "RequestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvanceReversalRequests_AspNetUsers_ReviewedBy_TenantId",
                table: "FarmerAdvanceReversalRequests",
                columns: new[] { "ReviewedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvances_AspNetUsers_ApprovedBy_TenantId",
                table: "FarmerAdvances",
                columns: new[] { "ApprovedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvances_AspNetUsers_CancelledBy_TenantId",
                table: "FarmerAdvances",
                columns: new[] { "CancelledBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvances_AspNetUsers_CreatedBy_TenantId",
                table: "FarmerAdvances",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvances_AspNetUsers_RejectedBy_TenantId",
                table: "FarmerAdvances",
                columns: new[] { "RejectedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerLedgerEntries_AspNetUsers_PostedBy_TenantId",
                table: "FarmerLedgerEntries",
                columns: new[] { "PostedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerPaymentAdjustments_AspNetUsers_RequestedBy_TenantId",
                table: "FarmerPaymentAdjustments",
                columns: new[] { "RequestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerPaymentAdjustments_AspNetUsers_ReviewedBy_TenantId",
                table: "FarmerPaymentAdjustments",
                columns: new[] { "ReviewedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerPayments_AspNetUsers_RecordedBy_TenantId",
                table: "FarmerPayments",
                columns: new[] { "RecordedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerSettlementAddenda_AspNetUsers_RequestedBy_TenantId",
                table: "FarmerSettlementAddenda",
                columns: new[] { "RequestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerSettlementAddenda_AspNetUsers_ReviewedBy_TenantId",
                table: "FarmerSettlementAddenda",
                columns: new[] { "ReviewedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerSettlementReversals_AspNetUsers_RequestedBy_TenantId",
                table: "FarmerSettlementReversals",
                columns: new[] { "RequestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerSettlementReversals_AspNetUsers_ReviewedBy_TenantId",
                table: "FarmerSettlementReversals",
                columns: new[] { "ReviewedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerSettlements_AspNetUsers_CreatedBy_TenantId",
                table: "FarmerSettlements",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerSettlements_AspNetUsers_FinalizedBy_TenantId",
                table: "FarmerSettlements",
                columns: new[] { "FinalizedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerSettlements_AspNetUsers_UpdatedBy_TenantId",
                table: "FarmerSettlements",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryCategories_AspNetUsers_CreatedBy_TenantId",
                table: "InventoryCategories",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryProducts_AspNetUsers_CreatedBy_TenantId",
                table: "InventoryProducts",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryProducts_AspNetUsers_UpdatedBy_TenantId",
                table: "InventoryProducts",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryPurchaseReturns_AspNetUsers_CreatedBy_TenantId",
                table: "InventoryPurchaseReturns",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryPurchases_AspNetUsers_CreatedBy_TenantId",
                table: "InventoryPurchases",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryPurchases_AspNetUsers_PostedBy_TenantId",
                table: "InventoryPurchases",
                columns: new[] { "PostedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventorySales_AspNetUsers_CreatedBy_TenantId",
                table: "InventorySales",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventorySales_AspNetUsers_PostedBy_TenantId",
                table: "InventorySales",
                columns: new[] { "PostedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventorySalesReturns_AspNetUsers_CreatedBy_TenantId",
                table: "InventorySalesReturns",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventorySuppliers_AspNetUsers_CreatedBy_TenantId",
                table: "InventorySuppliers",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkAdulterationTests_AspNetUsers_TestedBy_TenantId",
                table: "MilkAdulterationTests",
                columns: new[] { "TestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkCollectionAdjustments_AspNetUsers_RequestedBy_TenantId",
                table: "MilkCollectionAdjustments",
                columns: new[] { "RequestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkCollectionAdjustments_AspNetUsers_ReviewedBy_TenantId",
                table: "MilkCollectionAdjustments",
                columns: new[] { "ReviewedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkCollectionCorrections_AspNetUsers_RequestedBy_TenantId",
                table: "MilkCollectionCorrections",
                columns: new[] { "RequestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkCollectionCorrections_AspNetUsers_ReviewedBy_TenantId",
                table: "MilkCollectionCorrections",
                columns: new[] { "ReviewedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkCollections_AspNetUsers_CreatedBy_TenantId",
                table: "MilkCollections",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkCollections_AspNetUsers_UpdatedBy_TenantId",
                table: "MilkCollections",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkPricingHistories_AspNetUsers_CalculatedBy_TenantId",
                table: "MilkPricingHistories",
                columns: new[] { "CalculatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualityDecisions_AspNetUsers_DecidedBy_TenantId",
                table: "MilkQualityDecisions",
                columns: new[] { "DecidedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualityPriceSegments_AspNetUsers_CalculatedBy_TenantId",
                table: "MilkQualityPriceSegments",
                columns: new[] { "CalculatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualityRetestHistories_AspNetUsers_PerformedBy_TenantId",
                table: "MilkQualityRetestHistories",
                columns: new[] { "PerformedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualityRetestRequests_AspNetUsers_RequestedBy_TenantId",
                table: "MilkQualityRetestRequests",
                columns: new[] { "RequestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualityRetestRequests_AspNetUsers_ReviewedBy_TenantId",
                table: "MilkQualityRetestRequests",
                columns: new[] { "ReviewedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualitySamples_AspNetUsers_CollectedBy_TenantId",
                table: "MilkQualitySamples",
                columns: new[] { "CollectedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualitySamples_AspNetUsers_CreatedBy_TenantId",
                table: "MilkQualitySamples",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualityStandards_AspNetUsers_ApprovedBy_TenantId",
                table: "MilkQualityStandards",
                columns: new[] { "ApprovedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualityStandards_AspNetUsers_CreatedBy_TenantId",
                table: "MilkQualityStandards",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualityTestAttempts_AspNetUsers_TestedBy_TenantId",
                table: "MilkQualityTestAttempts",
                columns: new[] { "TestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkRateCharts_AspNetUsers_ActivatedBy_TenantId",
                table: "MilkRateCharts",
                columns: new[] { "ActivatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkRateCharts_AspNetUsers_ApprovedBy_TenantId",
                table: "MilkRateCharts",
                columns: new[] { "ApprovedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkRateCharts_AspNetUsers_CreatedBy_TenantId",
                table: "MilkRateCharts",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkRateCharts_AspNetUsers_UpdatedBy_TenantId",
                table: "MilkRateCharts",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OperationalAuditLogs_AspNetUsers_PerformedBy_TenantId",
                table: "OperationalAuditLogs",
                columns: new[] { "PerformedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RouteVillages_AspNetUsers_CreatedBy_TenantId",
                table: "RouteVillages",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RouteVillages_AspNetUsers_UpdatedBy_TenantId",
                table: "RouteVillages",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantMilkCollectionSettings_AspNetUsers_UpdatedBy_TenantId",
                table: "TenantMilkCollectionSettings",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantMilkPricingSettings_AspNetUsers_UpdatedBy_TenantId",
                table: "TenantMilkPricingSettings",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantQualityConfigurations_AspNetUsers_CreatedBy_TenantId",
                table: "TenantQualityConfigurations",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantUserPermissionGrants_AspNetUsers_GrantedBy_TenantId",
                table: "TenantUserPermissionGrants",
                columns: new[] { "GrantedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantUserPermissionGrants_AspNetUsers_RevokedBy_TenantId",
                table: "TenantUserPermissionGrants",
                columns: new[] { "RevokedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantUserPermissionGrants_AspNetUsers_UserId_TenantId",
                table: "TenantUserPermissionGrants",
                columns: new[] { "UserId", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Villages_AspNetUsers_CreatedBy_TenantId",
                table: "Villages",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Villages_AspNetUsers_UpdatedBy_TenantId",
                table: "Villages",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantMembershipKey" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CollectionRoutes_AspNetUsers_CreatedBy_TenantId",
                table: "CollectionRoutes");

            migrationBuilder.DropForeignKey(
                name: "FK_CollectionRoutes_AspNetUsers_UpdatedBy_TenantId",
                table: "CollectionRoutes");

            migrationBuilder.DropForeignKey(
                name: "FK_CollectorRouteAssignments_AspNetUsers_CreatedBy_TenantId",
                table: "CollectorRouteAssignments");

            migrationBuilder.DropForeignKey(
                name: "FK_CollectorRouteAssignments_AspNetUsers_EndedBy_TenantId",
                table: "CollectorRouteAssignments");

            migrationBuilder.DropForeignKey(
                name: "FK_Collectors_AspNetUsers_ApplicationUserId_TenantId",
                table: "Collectors");

            migrationBuilder.DropForeignKey(
                name: "FK_Collectors_AspNetUsers_CreatedBy_TenantId",
                table: "Collectors");

            migrationBuilder.DropForeignKey(
                name: "FK_Collectors_AspNetUsers_UpdatedBy_TenantId",
                table: "Collectors");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvanceDisbursements_AspNetUsers_ConfirmedBy_TenantId",
                table: "FarmerAdvanceDisbursements");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvanceRecoveries_AspNetUsers_CreatedBy_TenantId",
                table: "FarmerAdvanceRecoveries");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvanceRecoveryPlans_AspNetUsers_CreatedBy_TenantId",
                table: "FarmerAdvanceRecoveryPlans");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvanceReversalRequests_AspNetUsers_RequestedBy_TenantId",
                table: "FarmerAdvanceReversalRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvanceReversalRequests_AspNetUsers_ReviewedBy_TenantId",
                table: "FarmerAdvanceReversalRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvances_AspNetUsers_ApprovedBy_TenantId",
                table: "FarmerAdvances");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvances_AspNetUsers_CancelledBy_TenantId",
                table: "FarmerAdvances");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvances_AspNetUsers_CreatedBy_TenantId",
                table: "FarmerAdvances");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerAdvances_AspNetUsers_RejectedBy_TenantId",
                table: "FarmerAdvances");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerLedgerEntries_AspNetUsers_PostedBy_TenantId",
                table: "FarmerLedgerEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerPaymentAdjustments_AspNetUsers_RequestedBy_TenantId",
                table: "FarmerPaymentAdjustments");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerPaymentAdjustments_AspNetUsers_ReviewedBy_TenantId",
                table: "FarmerPaymentAdjustments");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerPayments_AspNetUsers_RecordedBy_TenantId",
                table: "FarmerPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerSettlementAddenda_AspNetUsers_RequestedBy_TenantId",
                table: "FarmerSettlementAddenda");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerSettlementAddenda_AspNetUsers_ReviewedBy_TenantId",
                table: "FarmerSettlementAddenda");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerSettlementReversals_AspNetUsers_RequestedBy_TenantId",
                table: "FarmerSettlementReversals");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerSettlementReversals_AspNetUsers_ReviewedBy_TenantId",
                table: "FarmerSettlementReversals");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerSettlements_AspNetUsers_CreatedBy_TenantId",
                table: "FarmerSettlements");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerSettlements_AspNetUsers_FinalizedBy_TenantId",
                table: "FarmerSettlements");

            migrationBuilder.DropForeignKey(
                name: "FK_FarmerSettlements_AspNetUsers_UpdatedBy_TenantId",
                table: "FarmerSettlements");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryCategories_AspNetUsers_CreatedBy_TenantId",
                table: "InventoryCategories");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryProducts_AspNetUsers_CreatedBy_TenantId",
                table: "InventoryProducts");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryProducts_AspNetUsers_UpdatedBy_TenantId",
                table: "InventoryProducts");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryPurchaseReturns_AspNetUsers_CreatedBy_TenantId",
                table: "InventoryPurchaseReturns");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryPurchases_AspNetUsers_CreatedBy_TenantId",
                table: "InventoryPurchases");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryPurchases_AspNetUsers_PostedBy_TenantId",
                table: "InventoryPurchases");

            migrationBuilder.DropForeignKey(
                name: "FK_InventorySales_AspNetUsers_CreatedBy_TenantId",
                table: "InventorySales");

            migrationBuilder.DropForeignKey(
                name: "FK_InventorySales_AspNetUsers_PostedBy_TenantId",
                table: "InventorySales");

            migrationBuilder.DropForeignKey(
                name: "FK_InventorySalesReturns_AspNetUsers_CreatedBy_TenantId",
                table: "InventorySalesReturns");

            migrationBuilder.DropForeignKey(
                name: "FK_InventorySuppliers_AspNetUsers_CreatedBy_TenantId",
                table: "InventorySuppliers");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkAdulterationTests_AspNetUsers_TestedBy_TenantId",
                table: "MilkAdulterationTests");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkCollectionAdjustments_AspNetUsers_RequestedBy_TenantId",
                table: "MilkCollectionAdjustments");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkCollectionAdjustments_AspNetUsers_ReviewedBy_TenantId",
                table: "MilkCollectionAdjustments");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkCollectionCorrections_AspNetUsers_RequestedBy_TenantId",
                table: "MilkCollectionCorrections");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkCollectionCorrections_AspNetUsers_ReviewedBy_TenantId",
                table: "MilkCollectionCorrections");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkCollections_AspNetUsers_CreatedBy_TenantId",
                table: "MilkCollections");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkCollections_AspNetUsers_UpdatedBy_TenantId",
                table: "MilkCollections");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkPricingHistories_AspNetUsers_CalculatedBy_TenantId",
                table: "MilkPricingHistories");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualityDecisions_AspNetUsers_DecidedBy_TenantId",
                table: "MilkQualityDecisions");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualityPriceSegments_AspNetUsers_CalculatedBy_TenantId",
                table: "MilkQualityPriceSegments");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualityRetestHistories_AspNetUsers_PerformedBy_TenantId",
                table: "MilkQualityRetestHistories");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualityRetestRequests_AspNetUsers_RequestedBy_TenantId",
                table: "MilkQualityRetestRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualityRetestRequests_AspNetUsers_ReviewedBy_TenantId",
                table: "MilkQualityRetestRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualitySamples_AspNetUsers_CollectedBy_TenantId",
                table: "MilkQualitySamples");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualitySamples_AspNetUsers_CreatedBy_TenantId",
                table: "MilkQualitySamples");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualityStandards_AspNetUsers_ApprovedBy_TenantId",
                table: "MilkQualityStandards");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualityStandards_AspNetUsers_CreatedBy_TenantId",
                table: "MilkQualityStandards");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkQualityTestAttempts_AspNetUsers_TestedBy_TenantId",
                table: "MilkQualityTestAttempts");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkRateCharts_AspNetUsers_ActivatedBy_TenantId",
                table: "MilkRateCharts");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkRateCharts_AspNetUsers_ApprovedBy_TenantId",
                table: "MilkRateCharts");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkRateCharts_AspNetUsers_CreatedBy_TenantId",
                table: "MilkRateCharts");

            migrationBuilder.DropForeignKey(
                name: "FK_MilkRateCharts_AspNetUsers_UpdatedBy_TenantId",
                table: "MilkRateCharts");

            migrationBuilder.DropForeignKey(
                name: "FK_OperationalAuditLogs_AspNetUsers_PerformedBy_TenantId",
                table: "OperationalAuditLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_RouteVillages_AspNetUsers_CreatedBy_TenantId",
                table: "RouteVillages");

            migrationBuilder.DropForeignKey(
                name: "FK_RouteVillages_AspNetUsers_UpdatedBy_TenantId",
                table: "RouteVillages");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantMilkCollectionSettings_AspNetUsers_UpdatedBy_TenantId",
                table: "TenantMilkCollectionSettings");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantMilkPricingSettings_AspNetUsers_UpdatedBy_TenantId",
                table: "TenantMilkPricingSettings");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantQualityConfigurations_AspNetUsers_CreatedBy_TenantId",
                table: "TenantQualityConfigurations");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantUserPermissionGrants_AspNetUsers_GrantedBy_TenantId",
                table: "TenantUserPermissionGrants");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantUserPermissionGrants_AspNetUsers_RevokedBy_TenantId",
                table: "TenantUserPermissionGrants");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantUserPermissionGrants_AspNetUsers_UserId_TenantId",
                table: "TenantUserPermissionGrants");

            migrationBuilder.DropForeignKey(
                name: "FK_Villages_AspNetUsers_CreatedBy_TenantId",
                table: "Villages");

            migrationBuilder.DropForeignKey(
                name: "FK_Villages_AspNetUsers_UpdatedBy_TenantId",
                table: "Villages");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_AspNetUsers_Id_TenantMembershipKey",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "TenantMembershipKey",
                table: "AspNetUsers");

            migrationBuilder.AlterColumn<Guid>(
                name: "TenantId",
                table: "AspNetUsers",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_AspNetUsers_Id_TenantId",
                table: "AspNetUsers",
                columns: new[] { "Id", "TenantId" });

            migrationBuilder.AddForeignKey(
                name: "FK_CollectionRoutes_AspNetUsers_CreatedBy_TenantId",
                table: "CollectionRoutes",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CollectionRoutes_AspNetUsers_UpdatedBy_TenantId",
                table: "CollectionRoutes",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CollectorRouteAssignments_AspNetUsers_CreatedBy_TenantId",
                table: "CollectorRouteAssignments",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CollectorRouteAssignments_AspNetUsers_EndedBy_TenantId",
                table: "CollectorRouteAssignments",
                columns: new[] { "EndedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Collectors_AspNetUsers_ApplicationUserId_TenantId",
                table: "Collectors",
                columns: new[] { "ApplicationUserId", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Collectors_AspNetUsers_CreatedBy_TenantId",
                table: "Collectors",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Collectors_AspNetUsers_UpdatedBy_TenantId",
                table: "Collectors",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvanceDisbursements_AspNetUsers_ConfirmedBy_TenantId",
                table: "FarmerAdvanceDisbursements",
                columns: new[] { "ConfirmedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvanceRecoveries_AspNetUsers_CreatedBy_TenantId",
                table: "FarmerAdvanceRecoveries",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvanceRecoveryPlans_AspNetUsers_CreatedBy_TenantId",
                table: "FarmerAdvanceRecoveryPlans",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvanceReversalRequests_AspNetUsers_RequestedBy_TenantId",
                table: "FarmerAdvanceReversalRequests",
                columns: new[] { "RequestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvanceReversalRequests_AspNetUsers_ReviewedBy_TenantId",
                table: "FarmerAdvanceReversalRequests",
                columns: new[] { "ReviewedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvances_AspNetUsers_ApprovedBy_TenantId",
                table: "FarmerAdvances",
                columns: new[] { "ApprovedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvances_AspNetUsers_CancelledBy_TenantId",
                table: "FarmerAdvances",
                columns: new[] { "CancelledBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvances_AspNetUsers_CreatedBy_TenantId",
                table: "FarmerAdvances",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerAdvances_AspNetUsers_RejectedBy_TenantId",
                table: "FarmerAdvances",
                columns: new[] { "RejectedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerLedgerEntries_AspNetUsers_PostedBy_TenantId",
                table: "FarmerLedgerEntries",
                columns: new[] { "PostedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerPaymentAdjustments_AspNetUsers_RequestedBy_TenantId",
                table: "FarmerPaymentAdjustments",
                columns: new[] { "RequestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerPaymentAdjustments_AspNetUsers_ReviewedBy_TenantId",
                table: "FarmerPaymentAdjustments",
                columns: new[] { "ReviewedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerPayments_AspNetUsers_RecordedBy_TenantId",
                table: "FarmerPayments",
                columns: new[] { "RecordedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerSettlementAddenda_AspNetUsers_RequestedBy_TenantId",
                table: "FarmerSettlementAddenda",
                columns: new[] { "RequestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerSettlementAddenda_AspNetUsers_ReviewedBy_TenantId",
                table: "FarmerSettlementAddenda",
                columns: new[] { "ReviewedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerSettlementReversals_AspNetUsers_RequestedBy_TenantId",
                table: "FarmerSettlementReversals",
                columns: new[] { "RequestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerSettlementReversals_AspNetUsers_ReviewedBy_TenantId",
                table: "FarmerSettlementReversals",
                columns: new[] { "ReviewedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerSettlements_AspNetUsers_CreatedBy_TenantId",
                table: "FarmerSettlements",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerSettlements_AspNetUsers_FinalizedBy_TenantId",
                table: "FarmerSettlements",
                columns: new[] { "FinalizedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FarmerSettlements_AspNetUsers_UpdatedBy_TenantId",
                table: "FarmerSettlements",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryCategories_AspNetUsers_CreatedBy_TenantId",
                table: "InventoryCategories",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryProducts_AspNetUsers_CreatedBy_TenantId",
                table: "InventoryProducts",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryProducts_AspNetUsers_UpdatedBy_TenantId",
                table: "InventoryProducts",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryPurchaseReturns_AspNetUsers_CreatedBy_TenantId",
                table: "InventoryPurchaseReturns",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryPurchases_AspNetUsers_CreatedBy_TenantId",
                table: "InventoryPurchases",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryPurchases_AspNetUsers_PostedBy_TenantId",
                table: "InventoryPurchases",
                columns: new[] { "PostedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventorySales_AspNetUsers_CreatedBy_TenantId",
                table: "InventorySales",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventorySales_AspNetUsers_PostedBy_TenantId",
                table: "InventorySales",
                columns: new[] { "PostedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventorySalesReturns_AspNetUsers_CreatedBy_TenantId",
                table: "InventorySalesReturns",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventorySuppliers_AspNetUsers_CreatedBy_TenantId",
                table: "InventorySuppliers",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkAdulterationTests_AspNetUsers_TestedBy_TenantId",
                table: "MilkAdulterationTests",
                columns: new[] { "TestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkCollectionAdjustments_AspNetUsers_RequestedBy_TenantId",
                table: "MilkCollectionAdjustments",
                columns: new[] { "RequestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkCollectionAdjustments_AspNetUsers_ReviewedBy_TenantId",
                table: "MilkCollectionAdjustments",
                columns: new[] { "ReviewedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkCollectionCorrections_AspNetUsers_RequestedBy_TenantId",
                table: "MilkCollectionCorrections",
                columns: new[] { "RequestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkCollectionCorrections_AspNetUsers_ReviewedBy_TenantId",
                table: "MilkCollectionCorrections",
                columns: new[] { "ReviewedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkCollections_AspNetUsers_CreatedBy_TenantId",
                table: "MilkCollections",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkCollections_AspNetUsers_UpdatedBy_TenantId",
                table: "MilkCollections",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkPricingHistories_AspNetUsers_CalculatedBy_TenantId",
                table: "MilkPricingHistories",
                columns: new[] { "CalculatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualityDecisions_AspNetUsers_DecidedBy_TenantId",
                table: "MilkQualityDecisions",
                columns: new[] { "DecidedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualityPriceSegments_AspNetUsers_CalculatedBy_TenantId",
                table: "MilkQualityPriceSegments",
                columns: new[] { "CalculatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualityRetestHistories_AspNetUsers_PerformedBy_TenantId",
                table: "MilkQualityRetestHistories",
                columns: new[] { "PerformedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualityRetestRequests_AspNetUsers_RequestedBy_TenantId",
                table: "MilkQualityRetestRequests",
                columns: new[] { "RequestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualityRetestRequests_AspNetUsers_ReviewedBy_TenantId",
                table: "MilkQualityRetestRequests",
                columns: new[] { "ReviewedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualitySamples_AspNetUsers_CollectedBy_TenantId",
                table: "MilkQualitySamples",
                columns: new[] { "CollectedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualitySamples_AspNetUsers_CreatedBy_TenantId",
                table: "MilkQualitySamples",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualityStandards_AspNetUsers_ApprovedBy_TenantId",
                table: "MilkQualityStandards",
                columns: new[] { "ApprovedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualityStandards_AspNetUsers_CreatedBy_TenantId",
                table: "MilkQualityStandards",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkQualityTestAttempts_AspNetUsers_TestedBy_TenantId",
                table: "MilkQualityTestAttempts",
                columns: new[] { "TestedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkRateCharts_AspNetUsers_ActivatedBy_TenantId",
                table: "MilkRateCharts",
                columns: new[] { "ActivatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkRateCharts_AspNetUsers_ApprovedBy_TenantId",
                table: "MilkRateCharts",
                columns: new[] { "ApprovedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkRateCharts_AspNetUsers_CreatedBy_TenantId",
                table: "MilkRateCharts",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MilkRateCharts_AspNetUsers_UpdatedBy_TenantId",
                table: "MilkRateCharts",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OperationalAuditLogs_AspNetUsers_PerformedBy_TenantId",
                table: "OperationalAuditLogs",
                columns: new[] { "PerformedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RouteVillages_AspNetUsers_CreatedBy_TenantId",
                table: "RouteVillages",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RouteVillages_AspNetUsers_UpdatedBy_TenantId",
                table: "RouteVillages",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantMilkCollectionSettings_AspNetUsers_UpdatedBy_TenantId",
                table: "TenantMilkCollectionSettings",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantMilkPricingSettings_AspNetUsers_UpdatedBy_TenantId",
                table: "TenantMilkPricingSettings",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantQualityConfigurations_AspNetUsers_CreatedBy_TenantId",
                table: "TenantQualityConfigurations",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantUserPermissionGrants_AspNetUsers_GrantedBy_TenantId",
                table: "TenantUserPermissionGrants",
                columns: new[] { "GrantedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantUserPermissionGrants_AspNetUsers_RevokedBy_TenantId",
                table: "TenantUserPermissionGrants",
                columns: new[] { "RevokedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantUserPermissionGrants_AspNetUsers_UserId_TenantId",
                table: "TenantUserPermissionGrants",
                columns: new[] { "UserId", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Villages_AspNetUsers_CreatedBy_TenantId",
                table: "Villages",
                columns: new[] { "CreatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Villages_AspNetUsers_UpdatedBy_TenantId",
                table: "Villages",
                columns: new[] { "UpdatedBy", "TenantId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "Id", "TenantId" },
                onDelete: ReferentialAction.Restrict);
        }
    }
}
