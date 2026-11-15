using DairyManagement.Core.Abstractions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using System.Security.Cryptography;

namespace DairyManagement.Data.Operations;

/// <summary>Encrypted private file storage for bank exports and bank response evidence.</summary>
public sealed class BankPaymentArtifactStorage : IBankPaymentArtifactStorage
{
    private readonly string _root;
    private readonly IDataProtector _protector;
    private readonly ISaasUsageMeter _meter;

    public BankPaymentArtifactStorage(IConfiguration configuration, IDataProtectionProvider provider, ISaasUsageMeter meter)
    {
        _root = Path.GetFullPath(configuration["BankPayments:ArtifactStorageRoot"]
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DairyManagement", "bank-payment-artifacts"));
        _protector = provider.CreateProtector("DairyManagement.BankPaymentArtifacts.v1");
        _meter = meter;
    }

    public async Task<string> StoreAsync(Guid tenantId, Guid artifactId, byte[] content, CancellationToken cancellationToken)
    {
        var key = $"{tenantId:N}/{artifactId:N}.dat";
        
        var encrypted = _protector.Protect(content);
        await SaasMeteredArtifactWriter.StoreAsync(_root, key, "BANK_PAYMENT", tenantId, encrypted, _meter, cancellationToken);
        return key;
    }

    public async Task<byte[]?> ReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        var path = SaasMeteredArtifactWriter.Resolve(_root, storageKey);
        if (!File.Exists(path)) return null;
        var encrypted = await File.ReadAllBytesAsync(path, cancellationToken);
        try { return _protector.Unprotect(encrypted); }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        { throw new InvalidDataException("Bank payment artifact could not be decrypted with the active Data Protection key ring.", exception); }
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        return SaasMeteredArtifactWriter.DeleteAsync(_root, storageKey, "BANK_PAYMENT", _meter, cancellationToken);
    }

    private string Resolve(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || Path.IsPathRooted(key) || key.Contains(':'))
            throw new InvalidOperationException("Invalid bank payment artifact key.");
        var normalized = key.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        var path = Path.GetFullPath(Path.Combine(_root, normalized));
        var prefix = _root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Artifact path escaped private storage.");
        return path;
    }
}

public sealed class BankAccountCipher(IDataProtectionProvider provider)
{
    private readonly IDataProtector _protector = provider.CreateProtector("DairyManagement.BeneficiaryBankAccount.v1");
    private readonly IDataProtector _responseProtector = provider.CreateProtector("DairyManagement.BankPaymentResponseRow.v1");
    public string Protect(string value) => _protector.Protect(value);
    public string Unprotect(string value) => _protector.Unprotect(value);
    public string ProtectResponseData(string value) => _responseProtector.Protect(value);
}
