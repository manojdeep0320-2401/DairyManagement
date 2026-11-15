using System.Security.Cryptography;
using DairyManagement.Core.Abstractions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;

namespace DairyManagement.Data.Operations;

/// <summary>Encrypted private storage for health attachments; paths are generated from tenant and artifact IDs.</summary>
public sealed class AnimalHealthArtifactStorage : IAnimalHealthArtifactStorage
{
    private readonly string _root;
    private readonly IDataProtector _protector;
    private readonly ISaasUsageMeter _meter;

    public AnimalHealthArtifactStorage(IConfiguration configuration, IDataProtectionProvider provider, ISaasUsageMeter meter)
    {
        _root = Path.GetFullPath(configuration["Livestock:ArtifactStorageRoot"]
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DairyManagement", "livestock-artifacts"));
        _protector = provider.CreateProtector("DairyManagement.AnimalHealthAttachments.v1");
        _meter = meter;
    }

    public async Task<string> StoreAsync(Guid tenantId, Guid artifactId, byte[] content, CancellationToken ct)
    {
        var key = $"{tenantId:N}/{artifactId:N}.dat";
        await SaasMeteredArtifactWriter.StoreAsync(_root, key, "LIVESTOCK", tenantId,
            _protector.Protect(content), _meter, ct);
        return key;
    }

    public async Task<byte[]?> ReadAsync(string storageKey, CancellationToken ct)
    {
        var path = SaasMeteredArtifactWriter.Resolve(_root, storageKey);
        if (!File.Exists(path)) return null;
        try { return _protector.Unprotect(await File.ReadAllBytesAsync(path, ct)); }
        catch (CryptographicException ex) { throw new InvalidDataException("Health attachment could not be decrypted with the active Data Protection key ring.", ex); }
    }

    public Task DeleteAsync(string storageKey, CancellationToken ct)
    {
        return SaasMeteredArtifactWriter.DeleteAsync(_root, storageKey, "LIVESTOCK", _meter, ct);
    }

    private string Resolve(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || Path.IsPathRooted(key) || key.Contains(':') || key.Contains("..", StringComparison.Ordinal))
            throw new InvalidOperationException("Invalid private livestock artifact key.");
        var path = Path.GetFullPath(Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar)));
        var prefix = _root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Artifact path escaped private storage.");
        return path;
    }
}
