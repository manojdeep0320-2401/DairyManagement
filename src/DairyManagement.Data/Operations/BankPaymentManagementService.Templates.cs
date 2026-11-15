using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class BankPaymentManagementService
{
    private static readonly HashSet<string> RequiredExportFields = new(StringComparer.OrdinalIgnoreCase)
        { "PaymentReference", "BeneficiaryName", "AccountNumber", "IFSC", "Amount" };

    public async Task<BankExportTemplateDetails> CreateTemplateAsync(CreateBankExportTemplateRequest request, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsManageTemplates, ct);
        var actor = RequireUserId();
        ValidateTemplateRequest(request);
        BankExportTemplate template;
        if (request.TemplateId.HasValue)
        {
            template = await Db.BankExportTemplates.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.TemplateId, ct)
                ?? throw new OperationalOperationException("Template was not found in this dairy.");
            if (!string.Equals(template.BankName, request.BankName.Trim(), StringComparison.OrdinalIgnoreCase)
                || !string.Equals(template.TemplateCode, request.TemplateCode.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new OperationalOperationException("A new version must retain its bank name and template code.");
        }
        else
        {
            var code = request.TemplateCode.Trim().ToUpperInvariant();
            if (await Db.BankExportTemplates.AnyAsync(x => x.TenantId == tenant && x.TemplateCode == code, ct))
                throw new OperationalOperationException("Template code already exists in this dairy. Create a new version of the existing template instead.");
            template = new BankExportTemplate { TenantId = tenant, TemplateCode = code, BankName = request.BankName.Trim(), CreatedBy = actor, IsActive = false };
            Db.BankExportTemplates.Add(template);
        }
        var number = await Db.BankExportTemplateVersions.Where(x => x.TenantId == tenant && x.TemplateId == template.Id)
            .Select(x => (int?)x.VersionNumber).MaxAsync(ct) ?? 0;
        var version = new BankExportTemplateVersion { TenantId = tenant, TemplateId = template.Id, VersionNumber = number + 1,
            SourceType = request.SourceType, FileFormat = request.FileFormat, EncodingName = request.EncodingName.Trim(),
            DateFormat = request.DateFormat.Trim(), AmountFormat = request.AmountFormat.Trim(),
            ColumnMappingsJson = JsonSerializer.Serialize(request.ColumnMappings.OrderBy(x => x.Order)),
            ResponseMappingsJson = JsonSerializer.Serialize(request.ResponseMappings),
            SpecificationReference = request.SpecificationReference.Trim(), SpecificationSha256 = request.SpecificationSha256.ToUpperInvariant(),
            CreatedBy = actor };
        Db.BankExportTemplateVersions.Add(version);
        AddAudit(tenant, "BankExportTemplateVersion", version.Id, "VersionDraftCreated", actor,
            $"template={template.TemplateCode}; bank={template.BankName}; format={version.FileFormat}; source={version.SourceType}; reason={request.Reason.Trim()}.");
        await Db.SaveChangesAsync(ct); return ToTemplateDetails(template, version);
    }

    public async Task<BankExportTemplateDetails> VerifyTemplateAsync(Guid versionId, VerifyBankExportTemplateRequest request,
        string fileName, Stream evidence, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsManageTemplates, ct); var actor = RequireUserId();
        var version = await Db.BankExportTemplateVersions.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == versionId, ct)
            ?? throw new OperationalOperationException("Template version was not found.");
        var template = await Db.BankExportTemplates.SingleAsync(x => x.TenantId == tenant && x.Id == version.TemplateId, ct);
        if (version.IsVerified) throw new OperationalOperationException("Verified template versions are immutable. Create a new version for changes.");
        if (version.CreatedBy == actor) throw new UnauthorizedAccessException("A different Owner or authorized Manager must verify the template evidence.");
        var name = Path.GetFileName(fileName); var extension = Path.GetExtension(name).ToLowerInvariant();
        if (extension is not (".pdf" or ".csv" or ".xlsx")) throw new OperationalOperationException("Template evidence must be a PDF, CSV or XLSX bank-provided sample/specification.");
        var bytes = await ReadBoundedAsync(evidence, 20 * 1024 * 1024, ct);
        if (bytes.Length == 0) throw new OperationalOperationException("Template evidence file is empty.");
        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        if (!string.Equals(hash, request.ExpectedSha256, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(hash, version.SpecificationSha256, StringComparison.OrdinalIgnoreCase))
            throw new OperationalOperationException("Evidence checksum does not match the checksum recorded for this template version.");
        var artifact = NewArtifact(tenant, BankPaymentArtifactKind.TemplateEvidence, name, EvidenceContentType(extension), bytes, actor,
            (await GetOrCreateSettingsAsync(tenant, ct)).ArtifactRetentionDays);
        var key = await _artifacts.StoreAsync(tenant, artifact.Id, bytes, ct); artifact.StorageKey = key;
        try
        {
            Db.BankPaymentArtifacts.Add(artifact); version.EvidenceArtifactId = artifact.Id; version.IsVerified = true; template.IsActive = true;
            version.VerifiedBy = actor; version.VerifiedAtUtc = DateTimeOffset.UtcNow;
            AddAudit(tenant, "BankExportTemplateVersion", version.Id, "VersionVerified", actor,
                $"bank={template.BankName}; evidenceHash={hash}; reference={version.SpecificationReference}; reason={request.Reason.Trim()}.");
            await Db.SaveChangesAsync(ct);
        }
        catch { await _artifacts.DeleteAsync(key, CancellationToken.None); throw; }
        return ToTemplateDetails(template, version);
    }

    public async Task<BankPaymentArtifactDetails> ExportBatchAsync(Guid batchId, Guid templateVersionId,
        string expectedRowVersion, CancellationToken ct)
    {
        var tenant = await RequireBankPermissionAsync(TenantMilkCollectionPermission.BankPaymentsExport, ct); var actor = RequireUserId();
        await using var transaction = await Db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var batch = await Db.BankPaymentBatches.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == batchId, ct)
            ?? throw new OperationalOperationException("Batch not found.");
        CheckVersion(batch.RowVersion, expectedRowVersion);
        if (batch.Status != BankPaymentBatchStatus.Approved) throw new OperationalOperationException("Only approved batches may be exported.");
        var version = await Db.BankExportTemplateVersions.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == templateVersionId, ct)
            ?? throw new OperationalOperationException("Template version was not found.");
        if (!await Db.BankExportTemplates.AnyAsync(x => x.TenantId == tenant && x.Id == version.TemplateId && x.IsActive, ct))
            throw new OperationalOperationException("The bank template is inactive.");
        if (!version.IsVerified || version.EvidenceArtifactId is null)
            throw new OperationalOperationException("This template has not been independently verified against a bank-provided sample/specification.");
        var now = DateTimeOffset.UtcNow;
        if (!await Db.BankPaymentArtifacts.AnyAsync(x => x.TenantId == tenant && x.Id == version.EvidenceArtifactId
            && x.Kind == BankPaymentArtifactKind.TemplateEvidence && x.DeletedAtUtc == null && x.ExpiresAtUtc > now, ct))
            throw new OperationalOperationException("The template evidence expired. Upload current bank specification evidence before exporting.");
        if (version.SourceType != batch.SourceType) throw new OperationalOperationException("Template source type does not match the batch.");
        var errors = await RevalidateBatchItemsAsync(batch, ct);
        if (errors.Count > 0) throw new OperationalOperationException("Batch revalidation failed: " + string.Join("; ", errors));
        var items = await Db.BankPaymentBatchItems.Where(x => x.TenantId == tenant && x.BatchId == batch.Id)
            .OrderBy(x => x.PaymentReference).ToListAsync(ct);
        var bytes = await GenerateExportAsync(batch, version, items, ct);
        var settings = await GetOrCreateSettingsAsync(tenant, ct);
        var extension = version.FileFormat == BankExportFileFormat.Csv ? ".csv" : ".xlsx";
        var fileName = $"{batch.BatchNumber}-{version.VersionNumber}{extension}";
        var artifact = NewArtifact(tenant, BankPaymentArtifactKind.Export, fileName,
            version.FileFormat == BankExportFileFormat.Csv ? "text/csv; charset=" + version.EncodingName : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            bytes, actor, settings.ArtifactRetentionDays);
        artifact.BatchId = batch.Id;
        var key = await _artifacts.StoreAsync(tenant, artifact.Id, bytes, ct); artifact.StorageKey = key;
        try
        {
            Db.BankPaymentArtifacts.Add(artifact); batch.BankExportTemplateVersionId = version.Id;
            batch.Status = BankPaymentBatchStatus.Exported; batch.ExportedAtUtc = DateTimeOffset.UtcNow; Touch(batch);
            foreach (var item in items) { item.Status = BankPaymentItemStatus.Exported; Touch(item); }
            AddAudit(tenant, "BankPaymentBatch", batch.Id, "BankFileExported", actor,
                $"artifact={artifact.Id}; sha256={artifact.Sha256}; template={version.Id}; items={items.Count}; amount={batch.TotalAmount:0.00}.");
            AddApprovalHistory(batch, "Exported", BankPaymentBatchStatus.Approved, batch.Status, actor, "Approved batch exported using verified template.");
            await Db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        }
        catch { await _artifacts.DeleteAsync(key, CancellationToken.None); throw; }
        return ToArtifactDetails(artifact);
    }

    public async Task<BankPaymentDownload?> DownloadArtifactAsync(Guid artifactId, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        var artifact = await Db.BankPaymentArtifacts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == artifactId, ct);
        if (artifact is null || artifact.DeletedAtUtc.HasValue) return null;
        var permission = artifact.Kind switch
        {
            BankPaymentArtifactKind.Export => TenantMilkCollectionPermission.BankPaymentsExport,
            BankPaymentArtifactKind.Response => TenantMilkCollectionPermission.BankPaymentsImportResponse,
            BankPaymentArtifactKind.TemplateEvidence => TenantMilkCollectionPermission.BankPaymentsManageTemplates,
            _ => throw new UnauthorizedAccessException("Artifact kind is not downloadable.")
        };
        await RequireBankPermissionAsync(permission, ct);
        if (artifact.ExpiresAtUtc <= DateTimeOffset.UtcNow) throw new OperationalOperationException("This secure artifact has expired under the dairy's retention policy.");
        var bytes = await _artifacts.ReadAsync(artifact.StorageKey, ct) ?? throw new FileNotFoundException("Secure payment artifact is missing.");
        if (bytes.LongLength != artifact.LengthBytes || !CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes), Convert.FromHexString(artifact.Sha256)))
            throw new InvalidDataException("Secure payment artifact integrity check failed.");
        AddAudit(tenant, "BankPaymentArtifact", artifact.Id, "ArtifactDownloaded", RequireUserId(), $"kind={artifact.Kind}; sha256={artifact.Sha256}.");
        await Db.SaveChangesAsync(ct);
        return new(artifact.FileName, artifact.ContentType, bytes);
    }

    private static void ValidateTemplateRequest(CreateBankExportTemplateRequest request)
    {
        if (!Enum.IsDefined(request.SourceType) || !Enum.IsDefined(request.FileFormat)) throw new OperationalOperationException("Choose a supported source and export format.");
        if (request.ColumnMappings.Count is < 1 or > 32) throw new OperationalOperationException("A template must map 1–32 output columns.");
        var mappings = request.ColumnMappings.OrderBy(x => x.Order).ToArray();
        if (mappings.Any(x => string.IsNullOrWhiteSpace(x.Field) || string.IsNullOrWhiteSpace(x.Header) || x.Order < 0)
            || mappings.Select(x => x.Order).Distinct().Count() != mappings.Length
            || mappings.Select(x => x.Header.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != mappings.Length
            || mappings.Any(x => !ExportFields.Contains(x.Field)))
            throw new OperationalOperationException("Template columns must have unique headers/order and use supported data fields.");
        var fields = mappings.Select(x => x.Field).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!RequiredExportFields.IsSubsetOf(fields)) throw new OperationalOperationException("Payment reference, beneficiary, account number, IFSC and amount columns are mandatory.");
        if (request.ResponseMappings is null || new[] { request.ResponseMappings.PaymentReferenceHeader,
            request.ResponseMappings.BankTransactionReferenceHeader, request.ResponseMappings.AmountHeader,
            request.ResponseMappings.StatusHeader }.Any(string.IsNullOrWhiteSpace))
            throw new OperationalOperationException("Response template must map payment reference, transaction reference, amount and status columns.");
        var responseHeaders = new[] { request.ResponseMappings.PaymentReferenceHeader.Trim(),
            request.ResponseMappings.BankTransactionReferenceHeader.Trim(), request.ResponseMappings.AmountHeader.Trim(),
            request.ResponseMappings.StatusHeader.Trim() };
        if (responseHeaders.Distinct(StringComparer.OrdinalIgnoreCase).Count() != responseHeaders.Length)
            throw new OperationalOperationException("Response payment reference, transaction reference, amount and status must use separate columns.");
        var responseStatuses = new[] { request.ResponseMappings.SuccessValue, request.ResponseMappings.FailureValue,
            request.ResponseMappings.ReturnedValue, request.ResponseMappings.PendingValue, request.ResponseMappings.UncertainValue };
        if (responseStatuses.Any(string.IsNullOrWhiteSpace) || responseStatuses.Distinct(StringComparer.OrdinalIgnoreCase).Count() != responseStatuses.Length)
            throw new OperationalOperationException("Configure a different response value for success, failure, returned, pending and uncertain statuses.");
        try { _ = Encoding.GetEncoding(request.EncodingName); }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        { throw new OperationalOperationException("Choose an encoding available on this server."); }
        try { _ = DateOnly.FromDateTime(DateTime.UtcNow).ToString(request.DateFormat, CultureInfo.InvariantCulture); _ = 123.45m.ToString(request.AmountFormat, CultureInfo.InvariantCulture); }
        catch (FormatException) { throw new OperationalOperationException("Date or amount format is invalid."); }
    }

    private async Task<byte[]> GenerateExportAsync(BankPaymentBatch batch, BankExportTemplateVersion template,
        IReadOnlyList<BankPaymentBatchItem> items, CancellationToken ct)
    {
        var mappings = JsonSerializer.Deserialize<List<BankExportColumnMapping>>(template.ColumnMappingsJson) ?? [];
        var rows = new List<string[]>(items.Count);
        foreach (var item in items)
        {
            ct.ThrowIfCancellationRequested();
            var accountNumber = _cipher.Unprotect(item.AccountNumberEncryptedSnapshot);
            rows.Add(mappings.OrderBy(x => x.Order).Select(mapping => ExportValue(mapping.Field, item, accountNumber, batch, template)).ToArray());
        }
        var ordered = mappings.OrderBy(x => x.Order).ToArray();
        if (template.FileFormat == BankExportFileFormat.Csv)
        {
            var encoding = Encoding.GetEncoding(template.EncodingName);
            var content = new StringBuilder(); content.AppendLine(string.Join(",", ordered.Select(x => Csv(ProtectFormula(x.Header)))));
            foreach (var row in rows) content.AppendLine(string.Join(",", row.Select((value, index) => Csv(ProtectFormula(value, ordered[index].Field)))));
            return encoding.GetBytes(content.ToString());
        }
        using var workbook = new XLWorkbook(); var sheet = workbook.Worksheets.Add("Payments");
        for (var column = 0; column < ordered.Length; column++)
        {
            var cell = sheet.Cell(1, column + 1); cell.Value = ProtectFormula(ordered[column].Header); cell.Style.Font.Bold = true;
            cell.Style.NumberFormat.Format = "@";
        }
        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        for (var column = 0; column < ordered.Length; column++)
        {
            var field = ordered[column].Field; var cell = sheet.Cell(rowIndex + 2, column + 1);
            var value = rows[rowIndex][column];
            if (field.Equals("Amount", StringComparison.OrdinalIgnoreCase) && decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount))
            { cell.Value = amount; cell.Style.NumberFormat.Format = template.AmountFormat; }
            else { cell.Value = ProtectFormula(value, field); cell.Style.NumberFormat.Format = "@"; }
        }
        sheet.SheetView.FreezeRows(1); sheet.Columns().AdjustToContents(12, 48);
        using var stream = new MemoryStream(); workbook.SaveAs(stream); return stream.ToArray();
    }

    private static string ExportValue(string field, BankPaymentBatchItem item, string accountNumber,
        BankPaymentBatch batch, BankExportTemplateVersion template) => field.ToLowerInvariant() switch
    {
        "paymentreference" => item.PaymentReference,
        "beneficiaryname" => item.BeneficiaryNameSnapshot,
        "accountnumber" => accountNumber,
        "ifsc" => item.IFSCSnapshot,
        "amount" => item.Amount.ToString(template.AmountFormat, CultureInfo.InvariantCulture),
        "currency" => batch.CurrencyCode,
        "paymentdate" => batch.BatchDate.ToString(template.DateFormat, CultureInfo.InvariantCulture),
        "bankname" => item.BankNameSnapshot,
        _ => throw new OperationalOperationException("Template contains an unsupported export field.")
    };

    private static string ProtectFormula(string? value, string? field = null)
    {
        var text = value ?? "";
        if (string.Equals(field, "AccountNumber", StringComparison.OrdinalIgnoreCase)) return text;
        var trimmed = text.TrimStart();
        return trimmed.Length > 0 && trimmed[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + text : text;
    }
    private static string Csv(string value) => "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private BankPaymentArtifact NewArtifact(Guid tenant, BankPaymentArtifactKind kind, string fileName,
        string contentType, byte[] bytes, string actor, int retentionDays)
    {
        return new BankPaymentArtifact { TenantId = tenant, Kind = kind, FileName = Path.GetFileName(fileName), ContentType = contentType,
            StorageKey = "pending", Sha256 = Convert.ToHexString(SHA256.HashData(bytes)), LengthBytes = bytes.LongLength,
            CreatedBy = actor, ExpiresAtUtc = DateTimeOffset.UtcNow.AddDays(retentionDays) };
    }

    private static BankPaymentArtifactDetails ToArtifactDetails(BankPaymentArtifact artifact)
        => new(artifact.Id, artifact.FileName, artifact.ContentType, artifact.Sha256, artifact.LengthBytes,
            artifact.CreatedAtUtc, artifact.ExpiresAtUtc, artifact.Kind);

    private static BankExportTemplateDetails ToTemplateDetails(BankExportTemplate template, BankExportTemplateVersion version)
        => new(template.Id, template.TemplateCode, template.BankName, version.Id, version.VersionNumber,
            version.SourceType, version.FileFormat, version.IsVerified, version.SpecificationReference,
            version.SpecificationSha256, version.VerifiedBy, version.VerifiedAtUtc,
            JsonSerializer.Deserialize<List<BankExportColumnMapping>>(version.ColumnMappingsJson) ?? []);

    private static async Task<byte[]> ReadBoundedAsync(Stream input, int maxBytes, CancellationToken ct)
    {
        await using var output = new MemoryStream(); var buffer = new byte[81920];
        while (true)
        {
            var read = await input.ReadAsync(buffer, ct); if (read == 0) break;
            if (output.Length + read > maxBytes) throw new OperationalOperationException("File exceeds the 20 MB upload limit.");
            await output.WriteAsync(buffer.AsMemory(0, read), ct);
        }
        return output.ToArray();
    }

    private static string EvidenceContentType(string extension) => extension switch
    { ".pdf" => "application/pdf", ".csv" => "text/csv", ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", _ => "application/octet-stream" };
}
