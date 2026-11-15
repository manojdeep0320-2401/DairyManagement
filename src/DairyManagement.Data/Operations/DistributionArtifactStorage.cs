using System.Security.Cryptography;
using DairyManagement.Core.Abstractions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;

namespace DairyManagement.Data.Operations;

/// <summary>Encrypted private storage for proof-of-delivery files. Keys never expose filesystem paths.</summary>
public sealed class DistributionArtifactStorage : IDistributionArtifactStorage
{
    private readonly string _root;
    private readonly IDataProtector _protector;
    private readonly ISaasUsageMeter _meter;

    public DistributionArtifactStorage(IConfiguration configuration, IDataProtectionProvider provider, ISaasUsageMeter meter)
    {
        _root = Path.GetFullPath(configuration["Distribution:ArtifactStorageRoot"]
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DairyManagement", "distribution-artifacts"));
        _protector = provider.CreateProtector("DairyManagement.DistributionProof.v1");
        _meter = meter;
    }

    public async Task<string> StoreAsync(Guid tenantId, Guid artifactId, byte[] content, CancellationToken cancellationToken)
    {
        var key = $"{tenantId:N}/{artifactId:N}.dat";
        await SaasMeteredArtifactWriter.StoreAsync(_root, key, "DISTRIBUTION", tenantId,
            _protector.Protect(content), _meter, cancellationToken);
        return key;
    }

    public async Task<byte[]?> ReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        var path = SaasMeteredArtifactWriter.Resolve(_root, storageKey); if (!File.Exists(path)) return null;
        try { return _protector.Unprotect(await File.ReadAllBytesAsync(path, cancellationToken)); }
        catch (CryptographicException exception) { throw new InvalidDataException("Delivery proof could not be decrypted with the active Data Protection key ring.", exception); }
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        return SaasMeteredArtifactWriter.DeleteAsync(_root, storageKey, "DISTRIBUTION", _meter, cancellationToken);
    }

    private string Resolve(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || Path.IsPathRooted(key) || key.Contains(':') || key.Contains("..", StringComparison.Ordinal))
            throw new InvalidOperationException("Invalid private distribution artifact key.");
        var path = Path.GetFullPath(Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar)));
        if (!path.StartsWith(_root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Artifact path escaped private storage.");
        return path;
    }
}
