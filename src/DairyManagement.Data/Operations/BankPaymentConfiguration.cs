using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DairyManagement.Data.Operations;

internal static class BankPaymentModel
{
    public static void Tenant<TEntity>(EntityTypeBuilder<TEntity> b) where TEntity : class, ITenantOwnedEntity
        => b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);

    public static PropertyBuilder<byte[]> Version(PropertyBuilder<byte[]> p) => p.IsRowVersion();
}

public sealed class BeneficiaryBankAccountConfiguration : IEntityTypeConfiguration<BeneficiaryBankAccount>
{
    public void Configure(EntityTypeBuilder<BeneficiaryBankAccount> b)
    {
        b.ToTable("BeneficiaryBankAccounts", t => t.HasCheckConstraint("CK_BeneficiaryBankAccounts_Last4", "LEN([AccountNumberLast4]) = 4"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.AccountHolderName).HasMaxLength(160).IsRequired(); b.Property(x => x.BankName).HasMaxLength(120).IsRequired();
        b.Property(x => x.AccountNumberEncrypted).HasMaxLength(2048).IsRequired(); b.Property(x => x.AccountNumberLast4).HasMaxLength(4).IsRequired();
        b.Property(x => x.IFSC).HasMaxLength(11).IsUnicode(false).IsRequired();
        b.Property(x => x.BeneficiaryType).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.AccountType).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.VerificationStatus).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.UpdatedBy).HasMaxLength(450);
        BankPaymentModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.BeneficiaryType, x.BeneficiaryId, x.IsActive });
        b.HasIndex(x => new { x.TenantId, x.BeneficiaryType, x.BeneficiaryId }).IsUnique()
            .HasFilter("[IsPrimary] = 1 AND [IsActive] = 1").HasDatabaseName("UX_BeneficiaryBankAccounts_PrimaryActive");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class BeneficiaryBankAccountHistoryConfiguration : IEntityTypeConfiguration<BeneficiaryBankAccountHistory>
{
    public void Configure(EntityTypeBuilder<BeneficiaryBankAccountHistory> b)
    {
        b.ToTable("BeneficiaryBankAccountHistory"); b.HasKey(x => x.Id);
        b.Property(x => x.Action).HasMaxLength(24).IsRequired(); b.Property(x => x.MaskedSnapshotJson).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(500).IsRequired(); b.Property(x => x.ChangedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.BeneficiaryType).HasConversion<string>().HasMaxLength(16);
        b.HasIndex(x => new { x.TenantId, x.BankAccountId, x.ChangedAtUtc });
        b.HasOne<BeneficiaryBankAccount>().WithMany().HasForeignKey(x => new { x.BankAccountId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        BankPaymentModel.Tenant(b);
    }
}

public sealed class TenantBankPaymentSettingsConfiguration : IEntityTypeConfiguration<TenantBankPaymentSettings>
{
    public void Configure(EntityTypeBuilder<TenantBankPaymentSettings> b)
    {
        b.ToTable("TenantBankPaymentSettings", t => t.HasCheckConstraint("CK_TenantBankPaymentSettings_Retention", "[ArtifactRetentionDays] BETWEEN 1 AND 3650"));
        b.HasKey(x => x.TenantId); b.Property(x => x.CurrencyCode).HasMaxLength(3).IsUnicode(false).IsRequired();
        b.Property(x => x.UpdatedBy).HasMaxLength(450);
        BankPaymentModel.Version(b.Property(x => x.RowVersion)); BankPaymentModel.Tenant(b);
    }
}

public sealed class BankPaymentBatchConfiguration : IEntityTypeConfiguration<BankPaymentBatch>
{
    public void Configure(EntityTypeBuilder<BankPaymentBatch> b)
    {
        b.ToTable("BankPaymentBatches", t => t.HasCheckConstraint("CK_BankPaymentBatches_Totals", "[TotalItems] >= 0 AND [TotalAmount] >= 0"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.BatchNumber).HasMaxLength(40).IsRequired(); b.Property(x => x.CurrencyCode).HasMaxLength(3).IsUnicode(false).IsRequired();
        b.Property(x => x.SourceType).HasConversion<string>().HasMaxLength(32); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.TotalAmount).HasPrecision(18, 2); b.Property(x => x.ValidationErrorsJson).HasMaxLength(8000).IsRequired();
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.ApprovedBy).HasMaxLength(450);
        b.Property(x => x.RejectedBy).HasMaxLength(450); b.Property(x => x.RejectionReason).HasMaxLength(500);
        BankPaymentModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.BatchNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAtUtc });
        b.HasOne<BankExportTemplateVersion>().WithMany().HasForeignKey(x => new { x.BankExportTemplateVersionId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        BankPaymentModel.Tenant(b);
    }
}

public sealed class BankPaymentBatchItemConfiguration : IEntityTypeConfiguration<BankPaymentBatchItem>
{
    public void Configure(EntityTypeBuilder<BankPaymentBatchItem> b)
    {
        b.ToTable("BankPaymentBatchItems", t => t.HasCheckConstraint("CK_BankPaymentBatchItems_Amount", "[Amount] > 0 AND ([ConfirmedAmount] IS NULL OR [ConfirmedAmount] > 0)"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.SourceType).HasConversion<string>().HasMaxLength(32); b.Property(x => x.BeneficiaryType).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.BeneficiaryNameSnapshot).HasMaxLength(160).IsRequired(); b.Property(x => x.AccountNumberEncryptedSnapshot).HasMaxLength(2048).IsRequired();
        b.Property(x => x.AccountLast4Snapshot).HasMaxLength(4).IsRequired(); b.Property(x => x.BankNameSnapshot).HasMaxLength(120).IsRequired();
        b.Property(x => x.IFSCSnapshot).HasMaxLength(11).IsUnicode(false).IsRequired(); b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.PaymentReference).HasMaxLength(64).IsRequired(); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.ReservationStatus).HasConversion<string>().HasMaxLength(16); b.Property(x => x.FailureReason).HasMaxLength(500);
        b.Property(x => x.BankTransactionReference).HasMaxLength(120); b.Property(x => x.ConfirmedAmount).HasPrecision(18, 2);
        b.Property(x => x.RetryReason).HasMaxLength(500); BankPaymentModel.Version(b.Property(x => x.RowVersion));
        b.HasIndex(x => new { x.TenantId, x.PaymentReference }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.SourcePaymentIdempotencyKey }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.BatchId, x.SourceType, x.SourceRecordId }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.SourceType, x.SourceRecordId, x.ReservationStatus });
        b.HasOne<BankPaymentBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<BeneficiaryBankAccount>().WithMany().HasForeignKey(x => new { x.BankAccountId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<BankPaymentBatchItem>().WithMany().HasForeignKey(x => new { x.RetryOfItemId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        BankPaymentModel.Tenant(b);
    }
}

public sealed class BankPaymentApprovalHistoryConfiguration : IEntityTypeConfiguration<BankPaymentApprovalHistory>
{
    public void Configure(EntityTypeBuilder<BankPaymentApprovalHistory> b)
    {
        b.ToTable("BankPaymentApprovalHistory"); b.HasKey(x => x.Id); b.Property(x => x.Action).HasMaxLength(32).IsRequired();
        b.Property(x => x.FromStatus).HasMaxLength(32); b.Property(x => x.ToStatus).HasMaxLength(32);
        b.Property(x => x.ActorId).HasMaxLength(450).IsRequired(); b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.HasOne<BankPaymentBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        BankPaymentModel.Tenant(b);
    }
}

public sealed class BankExportTemplateConfiguration : IEntityTypeConfiguration<BankExportTemplate>
{
    public void Configure(EntityTypeBuilder<BankExportTemplate> b)
    {
        b.ToTable("BankExportTemplates"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.TemplateCode).HasMaxLength(40).IsRequired(); b.Property(x => x.BankName).HasMaxLength(120).IsRequired();
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); b.HasIndex(x => new { x.TenantId, x.TemplateCode }).IsUnique();
        BankPaymentModel.Tenant(b);
    }
}

public sealed class BankExportTemplateVersionConfiguration : IEntityTypeConfiguration<BankExportTemplateVersion>
{
    public void Configure(EntityTypeBuilder<BankExportTemplateVersion> b)
    {
        b.ToTable("BankExportTemplateVersions"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.SourceType).HasConversion<string>().HasMaxLength(32); b.Property(x => x.FileFormat).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.EncodingName).HasMaxLength(32).IsRequired(); b.Property(x => x.DateFormat).HasMaxLength(40).IsRequired();
        b.Property(x => x.AmountFormat).HasMaxLength(40).IsRequired(); b.Property(x => x.ColumnMappingsJson).HasMaxLength(8000).IsRequired();
        b.Property(x => x.ResponseMappingsJson).HasMaxLength(4000).IsRequired(); b.Property(x => x.SpecificationSha256).HasMaxLength(64).IsRequired();
        b.Property(x => x.SpecificationReference).HasMaxLength(200).IsRequired(); b.Property(x => x.VerifiedBy).HasMaxLength(450); b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.TemplateId, x.VersionNumber }).IsUnique();
        b.HasOne<BankExportTemplate>().WithMany().HasForeignKey(x => new { x.TemplateId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        // EvidenceArtifactId is validated by the service. Omitting this FK avoids a template -> evidence -> batch -> template cycle.
        BankPaymentModel.Tenant(b);
    }
}

public sealed class BankPaymentArtifactConfiguration : IEntityTypeConfiguration<BankPaymentArtifact>
{
    public void Configure(EntityTypeBuilder<BankPaymentArtifact> b)
    {
        b.ToTable("BankPaymentArtifacts", t => t.HasCheckConstraint("CK_BankPaymentArtifacts_Length", "[LengthBytes] >= 0"));
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(24); b.Property(x => x.FileName).HasMaxLength(180).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired(); b.Property(x => x.StorageKey).HasMaxLength(500).IsRequired(); b.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); b.HasIndex(x => new { x.TenantId, x.BatchId, x.Kind, x.CreatedAtUtc });
        b.HasIndex(x => new { x.TenantId, x.BatchId, x.Sha256 }).IsUnique()
            .HasFilter("[Kind] = 'Response' AND [BatchId] IS NOT NULL").HasDatabaseName("UX_BankPaymentArtifacts_ResponseHash");
        b.HasOne<BankPaymentBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        BankPaymentModel.Tenant(b);
    }
}

public sealed class BankSubmissionRecordConfiguration : IEntityTypeConfiguration<BankSubmissionRecord>
{
    public void Configure(EntityTypeBuilder<BankSubmissionRecord> b)
    {
        b.ToTable("BankSubmissionRecords"); b.HasKey(x => x.Id); b.Property(x => x.BankSubmissionReference).HasMaxLength(120).IsRequired();
        b.Property(x => x.SubmittedBy).HasMaxLength(450).IsRequired(); b.Property(x => x.Notes).HasMaxLength(500);
        b.HasIndex(x => new { x.TenantId, x.BatchId, x.SubmittedAtUtc });
        b.HasIndex(x => new { x.TenantId, x.BankSubmissionReference }).IsUnique();
        b.HasOne<BankPaymentBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        BankPaymentModel.Tenant(b);
    }
}

public sealed class BankPaymentResponseImportConfiguration : IEntityTypeConfiguration<BankPaymentResponseImport>
{
    public void Configure(EntityTypeBuilder<BankPaymentResponseImport> b)
    {
        b.ToTable("BankPaymentResponseImports"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId });
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24); b.Property(x => x.ImportedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.ReviewedBy).HasMaxLength(450); b.Property(x => x.ReviewReason).HasMaxLength(500);
        BankPaymentModel.Version(b.Property(x => x.RowVersion));
        b.HasOne<BankPaymentBatch>().WithMany().HasForeignKey(x => new { x.BatchId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<BankExportTemplateVersion>().WithMany().HasForeignKey(x => new { x.TemplateVersionId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<BankPaymentArtifact>().WithMany().HasForeignKey(x => new { x.ArtifactId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        BankPaymentModel.Tenant(b);
    }
}

public sealed class BankPaymentResponseRowConfiguration : IEntityTypeConfiguration<BankPaymentResponseRow>
{
    public void Configure(EntityTypeBuilder<BankPaymentResponseRow> b)
    {
        b.ToTable("BankPaymentResponseRows"); b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.Id, x.TenantId }); b.Property(x => x.RowSha256).HasMaxLength(64).IsRequired();
        b.Property(x => x.PaymentReference).HasMaxLength(64); b.Property(x => x.ResolvedPaymentReference).HasMaxLength(64); b.Property(x => x.BankTransactionReference).HasMaxLength(120);
        b.Property(x => x.ConfirmedAmount).HasPrecision(18, 2); b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.MatchStatus).HasConversion<string>().HasMaxLength(24); b.Property(x => x.FailureReason).HasMaxLength(500);
        b.Property(x => x.RawRowEncryptedJson).HasMaxLength(8000).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.ImportId, x.RowNumber }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.ImportId, x.RowSha256 }).IsUnique();
        b.HasOne<BankPaymentResponseImport>().WithMany().HasForeignKey(x => new { x.ImportId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        BankPaymentModel.Tenant(b);
    }
}

public sealed class BankPaymentReconciliationConfiguration : IEntityTypeConfiguration<BankPaymentReconciliation>
{
    public void Configure(EntityTypeBuilder<BankPaymentReconciliation> b)
    {
        b.ToTable("BankPaymentReconciliations"); b.HasKey(x => x.Id); b.Property(x => x.Result).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.ConfirmedAmount).HasPrecision(18, 2); b.Property(x => x.BankTransactionReference).HasMaxLength(120);
        b.Property(x => x.ReconciledBy).HasMaxLength(450).IsRequired(); b.Property(x => x.ReviewReason).HasMaxLength(500).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.BatchItemId }).IsUnique();
        b.HasOne<BankPaymentBatchItem>().WithMany().HasForeignKey(x => new { x.BatchItemId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<BankPaymentResponseRow>().WithMany().HasForeignKey(x => new { x.ResponseRowId, x.TenantId }).HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        BankPaymentModel.Tenant(b);
    }
}

public sealed class BankPaymentLateConfirmationConfiguration : IEntityTypeConfiguration<BankPaymentLateConfirmation>
{
    public void Configure(EntityTypeBuilder<BankPaymentLateConfirmation> b)
    {
        b.ToTable("BankPaymentLateConfirmations", t => t.HasCheckConstraint("CK_BankPaymentLateConfirmations_Amount", "[ConfirmedAmount] > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.ConfirmedAmount).HasPrecision(18, 2);
        b.Property(x => x.BankTransactionReference).HasMaxLength(120).IsRequired();
        b.Property(x => x.ApprovedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.BatchItemId }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.ResponseRowId }).IsUnique();
        b.HasOne<BankPaymentBatchItem>().WithMany().HasForeignKey(x => new { x.BatchItemId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<BankPaymentResponseRow>().WithMany().HasForeignKey(x => new { x.ResponseRowId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        BankPaymentModel.Tenant(b);
    }
}
