using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

public static class SaasBillingConfiguration
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        var b = modelBuilder.Entity<SubscriptionPlan>();
        b.ToTable("SubscriptionPlans"); b.HasKey(x => x.Id); b.Property(x => x.Code).HasMaxLength(24).IsRequired();
        b.Property(x => x.DisplayName).HasMaxLength(80).IsRequired(); b.Property(x => x.Description).HasMaxLength(500);
        b.HasIndex(x => x.Code).IsUnique(); b.Property(x => x.RowVersion).HasMaxLength(8);
        b.HasData(new SubscriptionPlan { Id = Guid.Parse("18000000-0000-0000-0000-000000000001"), Code = "BASIC", DisplayName = "Basic", DisplayOrder = 1, IsEnabled = true, CreatedAtUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero) },
            new SubscriptionPlan { Id = Guid.Parse("18000000-0000-0000-0000-000000000002"), Code = "STANDARD", DisplayName = "Standard", DisplayOrder = 2, IsEnabled = true, CreatedAtUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero) },
            new SubscriptionPlan { Id = Guid.Parse("18000000-0000-0000-0000-000000000003"), Code = "PREMIUM", DisplayName = "Premium", DisplayOrder = 3, IsEnabled = true, CreatedAtUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero) });

        ConfigurePlanVersion(modelBuilder.Entity<SubscriptionPlanVersion>());
        ConfigurePrice(modelBuilder.Entity<SubscriptionPlanPrice>());
        ConfigureFeature(modelBuilder.Entity<SubscriptionPlanFeature>());
        ConfigureLimit(modelBuilder.Entity<SubscriptionPlanLimit>());
        ConfigureProvisioning(modelBuilder.Entity<TenantProvisioningRequest>());
        ConfigureProvisioningHistory(modelBuilder.Entity<TenantProvisioningHistory>());
        ConfigureTrialEligibility(modelBuilder.Entity<TrialEligibilityRecord>());
        ConfigureTrial(modelBuilder.Entity<TenantTrial>());
        ConfigureTrialExtension(modelBuilder.Entity<TrialExtensionHistory>());
        ConfigureSubscription(modelBuilder.Entity<TenantSubscription>());
        ConfigureCycle(modelBuilder.Entity<SubscriptionBillingCycle>());
        ConfigureSnapshot(modelBuilder.Entity<TenantEntitlementSnapshot>());
        ConfigureCounter(modelBuilder.Entity<TenantUsageCounter>());
        ConfigureInvoice(modelBuilder.Entity<SubscriptionInvoice>());
        ConfigureInvoiceLine(modelBuilder.Entity<SubscriptionInvoiceLine>());
        ConfigureAdjustment(modelBuilder.Entity<SubscriptionAdjustment>());
        ConfigureTaxLine(modelBuilder.Entity<SubscriptionInvoiceTaxComponent>());
        ConfigurePayment(modelBuilder.Entity<SubscriptionPayment>());
        ConfigureWebhook(modelBuilder.Entity<GatewayWebhookEvent>());
        ConfigureRefund(modelBuilder.Entity<SubscriptionRefund>());
        ConfigureCreditNote(modelBuilder.Entity<SubscriptionCreditNote>());
        ConfigureReconciliation(modelBuilder.Entity<PaymentReconciliationRecord>());
        ConfigureCoupon(modelBuilder.Entity<SubscriptionCoupon>());
        ConfigureCouponRedemption(modelBuilder.Entity<SubscriptionCouponRedemption>());
        ConfigureTax(modelBuilder.Entity<SaasTaxConfiguration>());
        ConfigureSettings(modelBuilder.Entity<SaasPlatformSettings>());
        modelBuilder.Entity<SaasPlatformSettings>().HasData(new SaasPlatformSettings { Id = 1, TrialDays = 14, GracePeriodDays = 7, CurrencyCode = "INR", RegistrationEnabled = false, CheckoutEnabled = false, UpdatedAtUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), UpdatedByUserId = "System" });
        ConfigureAudit(modelBuilder.Entity<SaasAuditLog>());
    }

    private static void ConfigurePlanVersion(EntityTypeBuilder<SubscriptionPlanVersion> b)
    {
        b.ToTable("SubscriptionPlanVersions"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.PlanId });
        b.Property(x => x.CreatedByUserId).HasMaxLength(450).IsRequired(); b.Property(x => x.RowVersion).HasMaxLength(8);
        b.HasIndex(x => new { x.PlanId, x.VersionNumber }).IsUnique();
        b.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigurePrice(EntityTypeBuilder<SubscriptionPlanPrice> b)
    {
        b.ToTable("SubscriptionPlanPrices"); b.HasKey(x => x.Id); b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired(); b.HasIndex(x => new { x.PlanVersionId, x.Interval, x.EffectiveFromUtc }).IsUnique();
        b.HasOne<SubscriptionPlanVersion>().WithMany().HasForeignKey(x => x.PlanVersionId).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigureFeature(EntityTypeBuilder<SubscriptionPlanFeature> b)
    {
        b.ToTable("SubscriptionPlanFeatures"); b.HasKey(x => x.Id); b.Property(x => x.FeatureCode).HasMaxLength(80).IsRequired();
        b.HasIndex(x => new { x.PlanVersionId, x.FeatureCode }).IsUnique(); b.HasOne<SubscriptionPlanVersion>().WithMany().HasForeignKey(x => x.PlanVersionId).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigureLimit(EntityTypeBuilder<SubscriptionPlanLimit> b)
    {
        b.ToTable("SubscriptionPlanLimits"); b.HasKey(x => x.Id); b.Property(x => x.LimitCode).HasMaxLength(80).IsRequired(); b.Property(x => x.Unit).HasMaxLength(40).IsRequired();
        b.HasIndex(x => new { x.PlanVersionId, x.LimitCode }).IsUnique(); b.HasOne<SubscriptionPlanVersion>().WithMany().HasForeignKey(x => x.PlanVersionId).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigureProvisioning(EntityTypeBuilder<TenantProvisioningRequest> b)
    {
        b.ToTable("TenantProvisioningRequests"); b.HasKey(x => x.Id);
        b.Property(x => x.IdempotencyKey).HasMaxLength(80).IsRequired(); b.Property(x => x.DairyName).HasMaxLength(160).IsRequired();
        b.Property(x => x.TenantCode).HasMaxLength(20).IsRequired(); b.Property(x => x.OwnerName).HasMaxLength(160).IsRequired();
        b.Property(x => x.OwnerEmail).HasMaxLength(256).IsRequired(); b.Property(x => x.NormalizedOwnerEmail).HasMaxLength(256).IsRequired();
        b.Property(x => x.MobileNumber).HasMaxLength(32).IsRequired(); b.Property(x => x.NormalizedMobileNumber).HasMaxLength(32).IsRequired();
        b.Property(x => x.EmailVerificationHash).HasMaxLength(128).IsRequired(); b.Property(x => x.MobileVerificationHash).HasMaxLength(128).IsRequired();
        b.Property(x => x.Address).HasMaxLength(500); b.Property(x => x.Village).HasMaxLength(120); b.Property(x => x.District).HasMaxLength(120); b.Property(x => x.State).HasMaxLength(120); b.Property(x => x.RowVersion).HasMaxLength(8);
        b.HasIndex(x => x.IdempotencyKey).IsUnique(); b.HasIndex(x => new { x.NormalizedOwnerEmail, x.Status }); b.HasIndex(x => new { x.NormalizedMobileNumber, x.Status });
    }
    private static void ConfigureProvisioningHistory(EntityTypeBuilder<TenantProvisioningHistory> b)
    {
        b.ToTable("TenantProvisioningHistories"); b.HasKey(x => x.Id); b.Property(x => x.Action).HasMaxLength(80).IsRequired(); b.Property(x => x.ActorUserId).HasMaxLength(450).IsRequired(); b.Property(x => x.Details).HasMaxLength(1000);
        b.HasIndex(x => new { x.ProvisioningRequestId, x.OccurredAtUtc }); b.HasOne<TenantProvisioningRequest>().WithMany().HasForeignKey(x => x.ProvisioningRequestId).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigureTrialEligibility(EntityTypeBuilder<TrialEligibilityRecord> b)
    {
        b.ToTable("TrialEligibilityRecords"); b.HasKey(x => x.Id); b.Property(x => x.SubjectType).HasMaxLength(24).IsRequired(); b.Property(x => x.SubjectHash).HasMaxLength(128).IsRequired();
        b.HasIndex(x => new { x.SubjectType, x.SubjectHash }); b.HasIndex(x => x.ProvisioningRequestId);
    }
    private static void ConfigureTrial(EntityTypeBuilder<TenantTrial> b)
    {
        b.ToTable("TenantTrials"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.RowVersion).HasMaxLength(8);
        b.HasIndex(x => x.TenantId).IsUnique(); b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<SubscriptionPlanVersion>().WithMany().HasForeignKey(x => x.PlanVersionId).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigureTrialExtension(EntityTypeBuilder<TrialExtensionHistory> b)
    {
        b.ToTable("TrialExtensionHistories"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.Reason).HasMaxLength(500).IsRequired(); b.Property(x => x.ApprovedByUserId).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.TenantTrialId, x.CreatedAtUtc }); b.HasOne<TenantTrial>().WithMany().HasForeignKey(x => new { x.TenantTrialId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigureSubscription(EntityTypeBuilder<TenantSubscription> b)
    {
        b.ToTable("TenantSubscriptions"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.RowVersion).HasMaxLength(8);
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired(); b.Property(x => x.PriceSnapshot).HasPrecision(18, 2);
        b.HasIndex(x => x.TenantId).IsUnique().HasFilter("[State] IN (0, 1, 2, 3, 4)");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<SubscriptionPlanVersion>().WithMany().HasForeignKey(x => x.PlanVersionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<TenantTrial>().WithMany().HasForeignKey(x => new { x.TenantTrialId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigureCycle(EntityTypeBuilder<SubscriptionBillingCycle> b)
    {
        b.ToTable("SubscriptionBillingCycles"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.SubscriptionId, x.PeriodStartAtUtc });
        b.HasOne<TenantSubscription>().WithMany().HasForeignKey(x => new { x.SubscriptionId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigureSnapshot(EntityTypeBuilder<TenantEntitlementSnapshot> b)
    {
        b.ToTable("TenantEntitlementSnapshots"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.FeatureSnapshotJson).IsRequired(); b.Property(x => x.LimitSnapshotJson).IsRequired();
        b.Property(x => x.Source).HasMaxLength(40).IsRequired(); b.Property(x => x.OverrideReason).HasMaxLength(500); b.Property(x => x.CreatedByUserId).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.SubscriptionId, x.EffectiveFromUtc });
        b.HasOne<TenantSubscription>().WithMany().HasForeignKey(x => new { x.SubscriptionId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigureCounter(EntityTypeBuilder<TenantUsageCounter> b)
    {
        b.ToTable("TenantUsageCounters"); b.HasKey(x => new { x.TenantId, x.LimitCode }); b.Property(x => x.LimitCode).HasMaxLength(80).IsRequired(); b.Property(x => x.RowVersion).HasMaxLength(8);
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigureInvoice(EntityTypeBuilder<SubscriptionInvoice> b)
    {
        b.ToTable("SubscriptionInvoices"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.InvoiceNumber).HasMaxLength(40).IsRequired(); b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        b.Property(x => x.Subtotal).HasPrecision(18, 2); b.Property(x => x.DiscountAmount).HasPrecision(18, 2); b.Property(x => x.TaxAmount).HasPrecision(18, 2); b.Property(x => x.TotalAmount).HasPrecision(18, 2); b.Property(x => x.PaidAmount).HasPrecision(18, 2);
        b.Property(x => x.BilledToNameSnapshot).HasMaxLength(160).IsRequired(); b.Property(x => x.BilledToEmailSnapshot).HasMaxLength(256).IsRequired(); b.Property(x => x.TaxRegistrationSnapshot).HasMaxLength(32); b.Property(x => x.AddressSnapshot).HasMaxLength(1000); b.Property(x => x.SellerNameSnapshot).HasMaxLength(160).IsRequired(); b.Property(x => x.SellerTaxRegistrationSnapshot).HasMaxLength(32); b.Property(x => x.SellerAddressSnapshot).HasMaxLength(1000); b.Property(x => x.RowVersion).HasMaxLength(8);
        b.HasIndex(x => new { x.TenantId, x.InvoiceNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.SubscriptionId, x.IssuedAtUtc });
        b.HasOne<TenantSubscription>().WithMany().HasForeignKey(x => new { x.SubscriptionId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigureInvoiceLine(EntityTypeBuilder<SubscriptionInvoiceLine> b)
    {
        b.ToTable("SubscriptionInvoiceLines"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.Description).HasMaxLength(240).IsRequired(); b.Property(x => x.LineType).HasMaxLength(24).HasDefaultValue("Plan").IsRequired();
        b.Property(x => x.Quantity).HasPrecision(18, 4); b.Property(x => x.UnitAmount).HasPrecision(18, 2); b.Property(x => x.LineAmount).HasPrecision(18, 2); b.Property(x => x.TaxAmount).HasPrecision(18, 2); b.Property(x => x.PlanSnapshotJson).IsRequired();
        b.HasOne<SubscriptionInvoice>().WithMany().HasForeignKey(x => new { x.InvoiceId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigureAdjustment(EntityTypeBuilder<SubscriptionAdjustment> b)
    {
        b.ToTable("SubscriptionAdjustments"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired(); b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired(); b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.Property(x => x.RequestedByUserId).HasMaxLength(450).IsRequired(); b.Property(x => x.ReviewedByUserId).HasMaxLength(450);
        b.Property(x => x.ReviewReason).HasMaxLength(500); b.Property(x => x.RowVersion).HasMaxLength(8);
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.State, x.RequestedAtUtc });
        b.HasOne<TenantSubscription>().WithMany().HasForeignKey(x => new { x.SubscriptionId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<SubscriptionInvoice>().WithMany().HasForeignKey(x => new { x.AppliedInvoiceId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigureTaxLine(EntityTypeBuilder<SubscriptionInvoiceTaxComponent> b)
    {
        b.ToTable("SubscriptionInvoiceTaxComponents"); b.HasKey(x => x.Id); b.Property(x => x.ComponentCode).HasMaxLength(40).IsRequired(); b.Property(x => x.RatePercent).HasPrecision(9, 4); b.Property(x => x.TaxableAmount).HasPrecision(18, 2); b.Property(x => x.Amount).HasPrecision(18, 2);
        b.HasIndex(x => new { x.TenantId, x.InvoiceLineId, x.ComponentCode }).IsUnique(); b.HasOne<SubscriptionInvoiceLine>().WithMany().HasForeignKey(x => new { x.InvoiceLineId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigurePayment(EntityTypeBuilder<SubscriptionPayment> b)
    {
        b.ToTable("SubscriptionPayments"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired();
        b.Property(x => x.Gateway).HasMaxLength(32).IsRequired(); b.Property(x => x.GatewayOrderId).HasMaxLength(80); b.Property(x => x.GatewayPaymentId).HasMaxLength(80);
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired(); b.Property(x => x.Amount).HasPrecision(18, 2); b.Property(x => x.FailureCode).HasMaxLength(80); b.Property(x => x.RowVersion).HasMaxLength(8);
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique(); b.HasIndex(x => new { x.Gateway, x.GatewayOrderId }).IsUnique().HasFilter("[GatewayOrderId] IS NOT NULL"); b.HasIndex(x => new { x.Gateway, x.GatewayPaymentId }).IsUnique().HasFilter("[GatewayPaymentId] IS NOT NULL");
        b.HasOne<TenantSubscription>().WithMany().HasForeignKey(x => new { x.SubscriptionId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<SubscriptionInvoice>().WithMany().HasForeignKey(x => new { x.InvoiceId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigureWebhook(EntityTypeBuilder<GatewayWebhookEvent> b)
    {
        b.ToTable("GatewayWebhookEvents"); b.HasKey(x => x.Id); b.Property(x => x.Gateway).HasMaxLength(32).IsRequired(); b.Property(x => x.EventId).HasMaxLength(120).IsRequired();
        b.Property(x => x.EventType).HasMaxLength(80).IsRequired(); b.Property(x => x.GatewayOrderId).HasMaxLength(80); b.Property(x => x.GatewayPaymentId).HasMaxLength(80); b.Property(x => x.GatewayRefundId).HasMaxLength(80);
        b.Property(x => x.CurrencyCode).HasMaxLength(3); b.Property(x => x.PayloadSha256).HasMaxLength(64).IsRequired(); b.Property(x => x.FailureSummary).HasMaxLength(500);
        b.HasIndex(x => new { x.Gateway, x.EventId }).IsUnique(); b.HasIndex(x => new { x.State, x.ReceivedAtUtc });
    }
    private static void ConfigureRefund(EntityTypeBuilder<SubscriptionRefund> b)
    {
        b.ToTable("SubscriptionRefunds"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired(); b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.Reason).HasMaxLength(500).IsRequired(); b.Property(x => x.GatewayRefundId).HasMaxLength(100); b.Property(x => x.RequestedByUserId).HasMaxLength(450).IsRequired(); b.Property(x => x.ApprovedByUserId).HasMaxLength(450);
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.SubscriptionPaymentId, x.State });
        b.HasOne<SubscriptionPayment>().WithMany().HasForeignKey(x => new { x.SubscriptionPaymentId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigureCreditNote(EntityTypeBuilder<SubscriptionCreditNote> b)
    {
        b.ToTable("SubscriptionCreditNotes"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.CreditNoteNumber).HasMaxLength(40).IsRequired(); b.Property(x => x.Amount).HasPrecision(18, 2); b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired(); b.Property(x => x.Reason).HasMaxLength(500).IsRequired(); b.Property(x => x.IssuedByUserId).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.CreditNoteNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.RefundId }).IsUnique(); b.HasOne<SubscriptionInvoice>().WithMany().HasForeignKey(x => new { x.InvoiceId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict); b.HasOne<SubscriptionRefund>().WithMany().HasForeignKey(x => new { x.RefundId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigureReconciliation(EntityTypeBuilder<PaymentReconciliationRecord> b)
    {
        b.ToTable("PaymentReconciliationRecords"); b.HasKey(x => x.Id); b.Property(x => x.Gateway).HasMaxLength(32).IsRequired(); b.Property(x => x.ReconciliationKey).HasMaxLength(120).IsRequired(); b.Property(x => x.GatewayOrderId).HasMaxLength(80); b.Property(x => x.GatewayPaymentId).HasMaxLength(80); b.Property(x => x.Result).HasMaxLength(60).IsRequired(); b.Property(x => x.Details).HasMaxLength(1000); b.Property(x => x.ActorUserId).HasMaxLength(450).IsRequired(); b.HasIndex(x => new { x.Gateway, x.ReconciliationKey }).IsUnique(); b.HasIndex(x => new { x.Gateway, x.GatewayPaymentId });
    }
    private static void ConfigureCoupon(EntityTypeBuilder<SubscriptionCoupon> b)
    {
        b.ToTable("SubscriptionCoupons"); b.HasKey(x => x.Id); b.Property(x => x.Code).HasMaxLength(32).IsRequired(); b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired(); b.Property(x => x.DiscountValue).HasPrecision(18, 2); b.Property(x => x.CreatedByUserId).HasMaxLength(450).IsRequired();
        b.Property(x => x.RowVersion).HasMaxLength(8); b.HasIndex(x => x.Code).IsUnique();
    }
    private static void ConfigureCouponRedemption(EntityTypeBuilder<SubscriptionCouponRedemption> b)
    {
        b.ToTable("SubscriptionCouponRedemptions"); b.HasKey(x => x.Id); b.Property(x => x.DiscountAmount).HasPrecision(18, 2); b.HasIndex(x => new { x.TenantId, x.CouponId }).IsUnique();
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict); b.HasOne<SubscriptionCoupon>().WithMany().HasForeignKey(x => x.CouponId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<SubscriptionInvoice>().WithMany().HasForeignKey(x => new { x.InvoiceId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigureTax(EntityTypeBuilder<SaasTaxConfiguration> b)
    {
        b.ToTable("SaasTaxConfigurations"); b.HasKey(x => x.Id); b.Property(x => x.TaxCode).HasMaxLength(40).IsRequired(); b.Property(x => x.ComponentCode).HasMaxLength(40).IsRequired(); b.Property(x => x.RatePercent).HasPrecision(9, 4); b.Property(x => x.LegalReference).HasMaxLength(500);
        b.HasIndex(x => new { x.TaxCode, x.ComponentCode, x.EffectiveFromUtc }).IsUnique();
    }
    private static void ConfigureSettings(EntityTypeBuilder<SaasPlatformSettings> b)
    {
        b.ToTable("SaasPlatformSettings"); b.HasKey(x => x.Id); b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired(); b.Property(x => x.TaxCode).HasMaxLength(40); b.Property(x => x.SellerName).HasMaxLength(160).IsRequired(); b.Property(x => x.SellerTaxRegistration).HasMaxLength(32); b.Property(x => x.SellerAddress).HasMaxLength(1000); b.Property(x => x.SellerState).HasMaxLength(120); b.Property(x => x.UpdatedByUserId).HasMaxLength(450).IsRequired(); b.Property(x => x.RowVersion).HasMaxLength(8);
    }
    private static void ConfigureAudit(EntityTypeBuilder<SaasAuditLog> b)
    {
        b.ToTable("SaasAuditLogs"); b.HasKey(x => x.Id); b.Property(x => x.ActorUserId).HasMaxLength(450).IsRequired(); b.Property(x => x.Action).HasMaxLength(100).IsRequired(); b.Property(x => x.EntityType).HasMaxLength(100).IsRequired(); b.Property(x => x.EntityId).HasMaxLength(100); b.Property(x => x.Reason).HasMaxLength(1000); b.HasIndex(x => new { x.TenantId, x.OccurredAtUtc });
    }
}
