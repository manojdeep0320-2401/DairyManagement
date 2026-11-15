using System.Security.Cryptography;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class ExpenseManagementService
{
    private const int MaxReceiptBytes = 10 * 1024 * 1024;
    private static readonly HashSet<string> AllowedReceiptExtensions = new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".jpg", ".jpeg", ".png" };

    public async Task<ExpenseAttachmentDetails> AddAttachmentAsync(Guid expenseId, string fileName, string contentType,
        Stream content, long length, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesCreate, ct); var actor = RequireUserId();
        if (length is < 1 or > MaxReceiptBytes) throw new OperationalOperationException("Receipt must be between 1 byte and 10 MB.");
        var extension = Path.GetExtension(fileName ?? "");
        if (!AllowedReceiptExtensions.Contains(extension)) throw new OperationalOperationException("Only PDF, JPG, JPEG, and PNG receipts are allowed.");
        await using var memory = new MemoryStream((int)length);
        var buffer = new byte[81920];
        while (true)
        {
            var read = await content.ReadAsync(buffer, ct);
            if (read == 0) break;
            if (memory.Length + read > MaxReceiptBytes) throw new OperationalOperationException("Receipt exceeds the 10 MB upload limit.");
            await memory.WriteAsync(buffer.AsMemory(0, read), ct);
        }
        if (memory.Length != length || memory.Length > MaxReceiptBytes) throw new OperationalOperationException("Uploaded file size does not match its content or exceeds 10 MB.");
        var bytes = memory.ToArray();
        var actualType = DetectContentType(bytes);
        if (actualType is null || !string.Equals(actualType, NormalizeContentType(contentType, extension), StringComparison.OrdinalIgnoreCase))
            throw new OperationalOperationException("The file content does not match the claimed receipt type.");
        var expense = await Db.DairyExpenses.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == expenseId, ct)
            ?? throw new OperationalOperationException("Expense not found.");
        await EnsureExpenseAccessAsync(tenant, expense.Id, ct);
        if (expense.Status is DairyExpenseStatus.Approved or DairyExpenseStatus.Rejected or DairyExpenseStatus.Cancelled)
            throw new OperationalOperationException("Receipts can be added only while an expense is a draft or pending approval.");
        var attachmentId = Guid.NewGuid();
        await using var scanStream = new MemoryStream(bytes, writable: false);
        var scanStatus = await _scanner.ScanAsync(scanStream, ct);
        var safeName = (Path.GetFileName(fileName) ?? "").Replace("\r", "").Replace("\n", "").Trim();
        if (safeName.Length == 0 || safeName.Length > 255) safeName = $"receipt{extension.ToLowerInvariant()}";
        await using var storedStream = new MemoryStream(bytes, writable: false);
        var storageKey = await _documents.StoreAsync(tenant, expenseId, attachmentId, storedStream, ct);
        var row = new ExpenseAttachment { Id = attachmentId, TenantId = tenant, ExpenseId = expenseId, StorageKey = storageKey,
            OriginalFileName = safeName, ContentType = actualType, LengthBytes = bytes.LongLength,
            Sha256 = Convert.ToHexString(SHA256.HashData(bytes)), ScanStatus = scanStatus, UploadedBy = actor };
        Touch(row); Db.ExpenseAttachments.Add(row); AddAudit(tenant, "ExpenseAttachment", row.Id, "Uploaded", actor,
            $"expense={expense.ExpenseNumber}; bytes={row.LengthBytes}; scan={scanStatus}.");
        await Db.SaveChangesAsync(ct);
        return new(row.Id, row.OriginalFileName, row.ContentType, row.LengthBytes, row.ScanStatus, row.UploadedBy, row.UploadedAtUtc);
    }

    public async Task<ExpenseDocumentContent?> GetAttachmentAsync(Guid attachmentId, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesView, ct);
        var row = await Db.ExpenseAttachments.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == attachmentId, ct);
        if (row is null) return null;
        await EnsureExpenseAccessAsync(tenant, row.ExpenseId, ct);
        if (row.ScanStatus != ExpenseDocumentScanStatus.Clean) throw new UnauthorizedAccessException("This receipt is unavailable until a malware scanner marks it clean.");
        await using var stream = await _documents.OpenReadAsync(row.StorageKey, ct) ?? throw new FileNotFoundException("Receipt file is missing from private storage.");
        await using var memory = new MemoryStream(); await stream.CopyToAsync(memory, ct);
        var bytes = memory.ToArray();
        if (bytes.LongLength != row.LengthBytes || !CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes), Convert.FromHexString(row.Sha256)))
            throw new InvalidDataException("Stored receipt integrity check failed.");
        AddAudit(tenant, "ExpenseAttachment", row.Id, "Downloaded", RequireUserId()); await Db.SaveChangesAsync(ct);
        return new(bytes, row.OriginalFileName, row.ContentType);
    }

    private static string? DetectContentType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 5 && bytes[..5].SequenceEqual("%PDF-"u8)) return "application/pdf";
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return "image/jpeg";
        if (bytes.Length >= 8 && bytes[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return "image/png";
        return null;
    }
    private static string NormalizeContentType(string? contentType, string extension)
    {
        var mapped = extension.ToLowerInvariant() switch { ".pdf" => "application/pdf", ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", _ => "" };
        return string.IsNullOrWhiteSpace(contentType) ? mapped : contentType.Split(';')[0].Trim();
    }
}
