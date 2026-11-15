using DairyManagement.Core.Abstractions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;

namespace DairyManagement.Data.Security;

public sealed class FileComplianceEvidenceStorage : IComplianceEvidenceStorage
{
    private const int MaximumBytes = 25 * 1024 * 1024;
    private readonly string _root;
    private readonly IDataProtector _protector;

    public FileComplianceEvidenceStorage(IConfiguration configuration, IDataProtectionProvider provider)
    {
        _root = Path.GetFullPath(configuration["ComplianceEvidence:StoragePath"]
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DairyManagement", "compliance-evidence"));
        Directory.CreateDirectory(_root);
        _protector = provider.CreateProtector("DairyManagement.Module19.ComplianceEvidence.v1");
    }

    public async Task<string> SaveAsync(Guid tenantId, Guid evidenceId, Stream content, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[64 * 1024];
        while (true)
        {
            var read = await content.ReadAsync(chunk, cancellationToken);
            if (read == 0) break;
            if (buffer.Length + read > MaximumBytes) throw new InvalidOperationException("Compliance evidence cannot exceed 25 MB.");
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }
        var protectedBytes = _protector.Protect(buffer.ToArray());
        var key = $"{tenantId:N}/{evidenceId:N}";
        var fullPath = ResolvePath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var temporary = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(temporary, protectedBytes, cancellationToken);
            File.Move(temporary, fullPath, overwrite: false);
            return key;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    public async Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        var path = ResolvePath(storageKey);
        if (!File.Exists(path)) return null;
        var protectedBytes = await File.ReadAllBytesAsync(path, cancellationToken);
        var clearBytes = _protector.Unprotect(protectedBytes);
        return new MemoryStream(clearBytes, writable: false);
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = ResolvePath(storageKey);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    private string ResolvePath(string storageKey)
    {
        var parts = storageKey.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || !Guid.TryParseExact(parts[0], "N", out _) || !Guid.TryParseExact(parts[1], "N", out _))
            throw new UnauthorizedAccessException("Invalid compliance evidence storage key.");
        var path = Path.GetFullPath(Path.Combine(_root, parts[0], parts[1] + ".protected"));
        var rootWithSeparator = _root.EndsWith(Path.DirectorySeparatorChar) ? _root : _root + Path.DirectorySeparatorChar;
        if (!path.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Invalid compliance evidence storage path.");
        return path;
    }
}
