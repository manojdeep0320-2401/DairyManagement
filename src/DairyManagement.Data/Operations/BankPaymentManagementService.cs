using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class BankPaymentManagementService : TenantOperationsServiceBase, IBankPaymentManagementService
{
    private static readonly Regex IfscPattern = new("^[A-Z]{4}0[A-Z0-9]{6}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly HashSet<string> ExportFields = new(StringComparer.OrdinalIgnoreCase)
        { "PaymentReference", "BeneficiaryName", "AccountNumber", "IFSC", "Amount", "Currency", "PaymentDate", "BankName" };
    private readonly ITenantMilkCollectionPermissionService _permissions;
    private readonly BankAccountCipher _cipher;
    private readonly IBankPaymentArtifactStorage _artifacts;

    public BankPaymentManagementService(ApplicationDbContext db, ITenantContext tenantContext,
        ITenantMilkCollectionPermissionService permissions, BankAccountCipher cipher, IBankPaymentArtifactStorage artifacts)
        : base(db, tenantContext)
    { _permissions = permissions; _cipher = cipher; _artifacts = artifacts; }

    private async Task<Guid> RequireBankPermissionAsync(TenantMilkCollectionPermission permission, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        if (TenantContext.IsOwner) return tenant;
        if (!TenantContext.IsManager || !await _permissions.HasAsync(permission, ct))
            throw new UnauthorizedAccessException($"This action requires the {permission} permission.");
        return tenant;
    }

    private async Task<Guid> RequireSensitiveBankPermissionAsync(CancellationToken ct)
    {
        var tenant = RequireTenantId();
        if (TenantContext.IsOwner) return tenant;
        if (!TenantContext.IsManager || !await _permissions.HasAsync(TenantMilkCollectionPermission.BankPaymentsViewSensitiveBankDetails, ct))
            throw new UnauthorizedAccessException("Bank account changes require BankPayments.ViewSensitiveBankDetails.");
        return tenant;
    }

    private Guid RequireOwner()
    {
        if (!TenantContext.IsOwner) throw new UnauthorizedAccessException("Only the dairy Owner can change bank-payment settings.");
        return RequireTenantId();
    }

    private void Touch(BeneficiaryBankAccount x) { if (!Db.Database.IsSqlServer()) x.RowVersion = RandomNumberGenerator.GetBytes(8); x.UpdatedAtUtc = DateTimeOffset.UtcNow; x.UpdatedBy = RequireUserId(); }
    private void Touch(TenantBankPaymentSettings x) { if (!Db.Database.IsSqlServer()) x.RowVersion = RandomNumberGenerator.GetBytes(8); x.UpdatedAtUtc = DateTimeOffset.UtcNow; x.UpdatedBy = RequireUserId(); }
    private void Touch(BankPaymentBatch x) { if (!Db.Database.IsSqlServer()) x.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void Touch(BankPaymentBatchItem x) { if (!Db.Database.IsSqlServer()) x.RowVersion = RandomNumberGenerator.GetBytes(8); }
    private void Touch(BankPaymentResponseImport x) { if (!Db.Database.IsSqlServer()) x.RowVersion = RandomNumberGenerator.GetBytes(8); }

    private static string Version(byte[] rowVersion) => Convert.ToBase64String(rowVersion);
    private static void CheckVersion(byte[] current, string? expected)
    {
        if (string.IsNullOrWhiteSpace(expected)) throw new OperationalOperationException("Reload the page before saving this change.");
        try { if (!CryptographicOperations.FixedTimeEquals(current, Convert.FromBase64String(expected))) throw new OperationalOperationException("This record changed. Reload and try again."); }
        catch (FormatException) { throw new OperationalOperationException("The concurrency token is invalid. Reload and try again."); }
    }

    public async Task<IReadOnlyList<BeneficiaryBankAccountDetails>> GetBeneficiariesAsync(BankBeneficiaryType? type, Guid? beneficiaryId, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsView, ct);
        var query = Db.BeneficiaryBankAccounts.AsNoTracking().Where(x => x.TenantId == tenant);
        if (type.HasValue) query = query.Where(x => x.BeneficiaryType == type);
        if (beneficiaryId.HasValue) query = query.Where(x => x.BeneficiaryId == beneficiaryId);
        var rows = await query.OrderBy(x => x.BeneficiaryType).ThenBy(x => x.BeneficiaryId).ThenByDescending(x => x.IsPrimary)
            .ThenBy(x => x.BankName).ToListAsync(ct);
        var farmerIds = rows.Where(x => x.BeneficiaryType == BankBeneficiaryType.Farmer).Select(x => x.BeneficiaryId).Distinct().ToArray();
        var workerIds = rows.Where(x => x.BeneficiaryType == BankBeneficiaryType.Worker).Select(x => x.BeneficiaryId).Distinct().ToArray();
        var farmers = farmerIds.Length == 0 ? new Dictionary<Guid, string>() : await Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenant && farmerIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.FullName, ct);
        var workers = workerIds.Length == 0 ? new Dictionary<Guid, string>() : await Db.Workers.AsNoTracking().Where(x => x.TenantId == tenant && workerIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.FullName, ct);
        return rows.Select(x => ToAccountDetails(x, x.BeneficiaryType == BankBeneficiaryType.Farmer
            ? farmers.GetValueOrDefault(x.BeneficiaryId) ?? "Inactive farmer" : workers.GetValueOrDefault(x.BeneficiaryId) ?? "Inactive worker")).ToArray();
    }

    public async Task<IReadOnlyList<BankBeneficiaryChoice>> GetBeneficiaryChoicesAsync(BankBeneficiaryType type, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsManageBeneficiaries, ct);
        if (type == BankBeneficiaryType.Farmer)
            return await Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenant && x.IsActive)
                .OrderBy(x => x.FullName).Select(x => new BankBeneficiaryChoice(x.Id, type, x.FullName)).ToListAsync(ct);
        if (type == BankBeneficiaryType.Worker)
            return await Db.Workers.AsNoTracking().Where(x => x.TenantId == tenant && x.EmploymentStatus == WorkerEmploymentStatus.Active)
                .OrderBy(x => x.FullName).Select(x => new BankBeneficiaryChoice(x.Id, type, x.FullName)).ToListAsync(ct);
        throw new OperationalOperationException("Choose a supported beneficiary type.");
    }

    public async Task<BeneficiaryBankAccountDetails> SaveBeneficiaryAccountAsync(Guid? id, UpsertBeneficiaryBankAccountRequest request, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsManageBeneficiaries, ct);
        await RequireSensitiveBankPermissionAsync(ct); var actor = RequireUserId();
        if (!Enum.IsDefined(request.BeneficiaryType) || !Enum.IsDefined(request.AccountType)) throw new OperationalOperationException("Choose a supported beneficiary and account type.");
        var accountNumber = NormalizeAccountNumber(request.AccountNumber);
        if (!Regex.IsMatch(accountNumber, "^[0-9]{6,18}$", RegexOptions.CultureInvariant)) throw new OperationalOperationException("Account number must contain 6 to 18 digits.");
        var ifsc = (request.IFSC ?? "").Trim().ToUpperInvariant();
        if (!IfscPattern.IsMatch(ifsc)) throw new OperationalOperationException("IFSC format is invalid. Format checks do not verify that the account exists.");
        var beneficiaryName = await ResolveBeneficiaryNameAsync(tenant, request.BeneficiaryType, request.BeneficiaryId, ct);
        var row = id.HasValue ? await Db.BeneficiaryBankAccounts.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct)
            ?? throw new OperationalOperationException("Bank account was not found in this dairy.") : null;
        if (row is not null)
        {
            CheckVersion(row.RowVersion, request.ExpectedRowVersion);
            if (row.BeneficiaryType != request.BeneficiaryType || row.BeneficiaryId != request.BeneficiaryId)
                throw new OperationalOperationException("An existing bank account cannot be moved to another beneficiary.");
            RecordAccountHistory(row, "Updated", request.Reason, actor);
        }
        else
        {
            row = new BeneficiaryBankAccount { TenantId = tenant, BeneficiaryType = request.BeneficiaryType,
                BeneficiaryId = request.BeneficiaryId, AccountHolderName = request.AccountHolderName.Trim(),
                BankName = request.BankName.Trim(), AccountNumberEncrypted = _cipher.Protect(accountNumber),
                AccountNumberLast4 = accountNumber[^4..], IFSC = ifsc, CreatedBy = actor };
            Db.BeneficiaryBankAccounts.Add(row);
        }

        if (request.IsPrimary && request.IsActive)
        {
            var otherPrimary = await Db.BeneficiaryBankAccounts.Where(x => x.TenantId == tenant && x.BeneficiaryType == request.BeneficiaryType
                && x.BeneficiaryId == request.BeneficiaryId && x.IsPrimary && x.IsActive && x.Id != row.Id).ToListAsync(ct);
            foreach (var other in otherPrimary)
            {
                RecordAccountHistory(other, "PrimaryCleared", "A different account was designated primary.", actor);
                other.IsPrimary = false; Touch(other);
            }
        }
        row.AccountHolderName = request.AccountHolderName.Trim(); row.BankName = request.BankName.Trim();
        row.AccountNumberEncrypted = _cipher.Protect(accountNumber); row.AccountNumberLast4 = accountNumber[^4..];
        row.IFSC = ifsc; row.AccountType = request.AccountType; row.IsPrimary = request.IsActive && request.IsPrimary;
        row.IsActive = request.IsActive; row.VerificationStatus = BankAccountVerificationStatus.FormatValidated;
        if (row.CreatedAtUtc == default) row.CreatedAtUtc = DateTimeOffset.UtcNow;
        Touch(row);
        if (id.HasValue) RecordAccountHistory(row, "AfterUpdate", request.Reason, actor);
        if (Db.Entry(row).State == EntityState.Added)
            RecordAccountHistory(row, "Created", request.Reason, actor);
        AddAudit(tenant, "BeneficiaryBankAccount", row.Id, id.HasValue ? "AccountUpdated" : "AccountCreated", actor,
            $"type={row.BeneficiaryType}; beneficiary={row.BeneficiaryId}; last4={row.AccountNumberLast4}; IFSC={row.IFSC}; reason={request.Reason.Trim()}.");
        await Db.SaveChangesAsync(ct);
        return ToAccountDetails(row, beneficiaryName);
    }

    public async Task<BeneficiaryBankAccountDetails> ChangeBeneficiaryBankAccountStatusAsync(Guid id,
        ChangeBankAccountStatusRequest request, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsManageBeneficiaries, ct);
        await RequireSensitiveBankPermissionAsync(ct);
        var row = await Db.BeneficiaryBankAccounts.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct)
            ?? throw new OperationalOperationException("Bank account was not found in this dairy.");
        CheckVersion(row.RowVersion, request.ExpectedRowVersion);
        if (row.IsActive == request.IsActive) throw new OperationalOperationException("The account already has the requested status.");
        var actor = RequireUserId();
        RecordAccountHistory(row, request.IsActive ? "ReactivatedBeforeChange" : "DeactivatedBeforeChange", request.Reason, actor);
        row.IsActive = request.IsActive;
        if (!row.IsActive) row.IsPrimary = false;
        Touch(row);
        RecordAccountHistory(row, request.IsActive ? "Reactivated" : "Deactivated", request.Reason, actor);
        AddAudit(tenant, "BeneficiaryBankAccount", row.Id, request.IsActive ? "AccountReactivated" : "AccountDeactivated", actor,
            $"last4={row.AccountNumberLast4}; reason={request.Reason.Trim()}.");
        await Db.SaveChangesAsync(ct);
        var name = row.BeneficiaryType == BankBeneficiaryType.Farmer
            ? await Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == row.BeneficiaryId).Select(x => x.FullName).SingleAsync(ct)
            : await Db.Workers.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == row.BeneficiaryId).Select(x => x.FullName).SingleAsync(ct);
        return ToAccountDetails(row, name);
    }

    public async Task<IReadOnlyList<BeneficiaryBankAccountHistoryDetails>> GetBeneficiaryAccountHistoryAsync(Guid id, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsView, ct);
        return await Db.BeneficiaryBankAccountHistory.AsNoTracking().Where(x => x.TenantId == tenant && x.BankAccountId == id)
            .OrderByDescending(x => x.ChangedAtUtc).Select(x => new BeneficiaryBankAccountHistoryDetails(x.Id, x.BankAccountId,
                x.Action, x.MaskedSnapshotJson, x.Reason, x.ChangedBy, x.ChangedAtUtc)).ToListAsync(ct);
    }

    private async Task<string> ResolveBeneficiaryNameAsync(Guid tenant, BankBeneficiaryType type, Guid beneficiaryId, CancellationToken ct)
    {
        if (beneficiaryId == Guid.Empty) throw new OperationalOperationException("Choose a beneficiary.");
        if (type == BankBeneficiaryType.Farmer)
            return await Db.Farmers.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == beneficiaryId && x.IsActive)
                .Select(x => x.FullName).SingleOrDefaultAsync(ct) ?? throw new OperationalOperationException("Active farmer was not found in this dairy.");
        if (type == BankBeneficiaryType.Worker)
            return await Db.Workers.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == beneficiaryId && x.EmploymentStatus == WorkerEmploymentStatus.Active)
                .Select(x => x.FullName).SingleOrDefaultAsync(ct) ?? throw new OperationalOperationException("Active worker was not found in this dairy.");
        throw new OperationalOperationException("Choose a supported beneficiary type.");
    }

    private void RecordAccountHistory(BeneficiaryBankAccount row, string action, string reason, string actor)
    {
        Db.BeneficiaryBankAccountHistory.Add(new BeneficiaryBankAccountHistory { TenantId = row.TenantId,
            BankAccountId = row.Id, BeneficiaryId = row.BeneficiaryId, BeneficiaryType = row.BeneficiaryType,
            Action = action, Reason = reason.Trim(), ChangedBy = actor,
            MaskedSnapshotJson = JsonSerializer.Serialize(new { row.AccountHolderName, row.BankName,
                Account = $"****{row.AccountNumberLast4}", row.IFSC, row.AccountType, row.IsPrimary, row.IsActive, row.VerificationStatus }) });
    }

    private static string NormalizeAccountNumber(string value) => (value ?? "").Trim().Replace(" ", "").Replace("-", "");
    private static BeneficiaryBankAccountDetails ToAccountDetails(BeneficiaryBankAccount x, string name)
        => new(x.Id, x.BeneficiaryType, x.BeneficiaryId, name, x.AccountHolderName, x.BankName,
            $"••••{x.AccountNumberLast4}", x.AccountNumberLast4, x.IFSC, x.AccountType, x.IsPrimary,
            x.VerificationStatus, x.IsActive, Version(x.RowVersion));

    public async Task<BankPaymentBatchPage> SearchBatchesAsync(BankPaymentBatchStatus? status, BankPaymentSourceType? sourceType,
        int page, int pageSize, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsView, ct);
        if (page < 1 || pageSize is < 1 or > 100) throw new OperationalOperationException("Page must be positive and page size must be between 1 and 100.");
        var query = Db.BankPaymentBatches.AsNoTracking().Where(x => x.TenantId == tenant);
        if (status.HasValue) query = query.Where(x => x.Status == status);
        if (sourceType.HasValue) query = query.Where(x => x.SourceType == sourceType);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.CreatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new BankPaymentBatchListItem(x.Id, x.BatchNumber, x.SourceType, x.Status, x.BatchDate, x.TotalItems, x.TotalAmount, x.CreatedAtUtc)).ToListAsync(ct);
        return new(items, page, pageSize, total);
    }

    public async Task<BankPaymentBatchDetails?> GetBatchAsync(Guid id, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsView, ct);
        var batch = await Db.BankPaymentBatches.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct);
        return batch is null ? null : await MapBatchAsync(batch, ct);
    }

    internal async Task<BankPaymentBatchDetails> MapBatchAsync(BankPaymentBatch batch, CancellationToken ct)
    {
        var items = await Db.BankPaymentBatchItems.AsNoTracking().Where(x => x.TenantId == batch.TenantId && x.BatchId == batch.Id)
            .OrderBy(x => x.CreatedAtUtc).Select(x => new BankPaymentBatchItemDetails(x.Id, x.SourceType, x.SourceRecordId,
                x.BeneficiaryType, x.BeneficiaryId, x.BeneficiaryNameSnapshot, $"••••{x.AccountLast4Snapshot}", x.BankNameSnapshot,
                x.IFSCSnapshot, x.Amount, x.PaymentReference, x.Status, x.ReservationStatus, x.FailureReason,
                x.BankTransactionReference, x.ConfirmedAmount, x.RetryOfItemId)).ToListAsync(ct);
        var errors = JsonSerializer.Deserialize<List<string>>(batch.ValidationErrorsJson) ?? [];
        return new(batch.Id, batch.BatchNumber, batch.SourceType, batch.Status, batch.BatchDate, batch.CurrencyCode,
            batch.TotalItems, batch.TotalAmount, batch.CreatedBy, batch.CreatedAtUtc, batch.ApprovedBy,
            batch.ApprovedAtUtc, batch.ExportedAtUtc, batch.SubmittedAtUtc, batch.RejectionReason,
            Version(batch.RowVersion), errors, items);
    }

    public async Task<IReadOnlyList<BankExportTemplateDetails>> GetTemplatesAsync(CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsView, ct);
        var versions = await Db.BankExportTemplateVersions.AsNoTracking().Where(x => x.TenantId == tenant)
            .Join(Db.BankExportTemplates.AsNoTracking(), version => new { version.TemplateId, version.TenantId },
                template => new { TemplateId = template.Id, template.TenantId }, (version, template) => new { version, template })
            .OrderBy(x => x.template.BankName).ThenBy(x => x.template.TemplateCode).ThenByDescending(x => x.version.VersionNumber).ToListAsync(ct);
        return versions.Select(x => new BankExportTemplateDetails(x.template.Id, x.template.TemplateCode, x.template.BankName,
            x.version.Id, x.version.VersionNumber, x.version.SourceType, x.version.FileFormat, x.version.IsVerified,
            x.version.SpecificationReference, x.version.SpecificationSha256, x.version.VerifiedBy, x.version.VerifiedAtUtc,
            JsonSerializer.Deserialize<List<BankExportColumnMapping>>(x.version.ColumnMappingsJson) ?? [])).ToArray();
    }

    public async Task<BankPaymentSettingsDetails> GetSettingsAsync(CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsView, ct);
        return ToSettings(await GetOrCreateSettingsAsync(tenant, ct));
    }

    public async Task<BankPaymentSettingsDetails> UpdateSettingsAsync(UpdateBankPaymentSettingsRequest request, CancellationToken ct)
    {
        var tenant = RequireOwner();
        if (request.ArtifactRetentionDays is < 1 or > 3650 || !string.Equals(request.CurrencyCode, "INR", StringComparison.OrdinalIgnoreCase))
            throw new OperationalOperationException("Artifact retention must be 1–3650 days and the MVP currency is INR.");
        var settings = await GetOrCreateSettingsAsync(tenant, ct); CheckVersion(settings.RowVersion, request.ExpectedRowVersion);
        settings.RequireMakerChecker = request.RequireMakerChecker; settings.RequireSeparateResponseReviewer = request.RequireSeparateResponseReviewer;
        settings.ArtifactRetentionDays = request.ArtifactRetentionDays; settings.CurrencyCode = "INR"; Touch(settings);
        AddAudit(tenant, "TenantBankPaymentSettings", tenant, "SettingsUpdated", RequireUserId(),
            $"makerChecker={settings.RequireMakerChecker}; separateReviewer={settings.RequireSeparateResponseReviewer}; retentionDays={settings.ArtifactRetentionDays}.");
        await Db.SaveChangesAsync(ct); return ToSettings(settings);
    }

    private async Task<TenantBankPaymentSettings> GetOrCreateSettingsAsync(Guid tenant, CancellationToken ct)
    {
        var settings = await Db.TenantBankPaymentSettings.SingleOrDefaultAsync(x => x.TenantId == tenant, ct);
        if (settings is not null) return settings;
        settings = new TenantBankPaymentSettings { TenantId = tenant, UpdatedBy = RequireUserId() };
        if (!Db.Database.IsSqlServer()) settings.RowVersion = RandomNumberGenerator.GetBytes(8);
        Db.TenantBankPaymentSettings.Add(settings); await Db.SaveChangesAsync(ct); return settings;
    }

    private static BankPaymentSettingsDetails ToSettings(TenantBankPaymentSettings x)
        => new(x.RequireMakerChecker, x.RequireSeparateResponseReviewer, x.ArtifactRetentionDays, x.CurrencyCode, Version(x.RowVersion));
}
