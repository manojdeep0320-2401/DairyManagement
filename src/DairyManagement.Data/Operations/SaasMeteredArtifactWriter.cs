using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;

namespace DairyManagement.Data.Operations;

internal static class SaasMeteredArtifactWriter
{
    public static async Task StoreAsync(string root, string storageKey, string providerCode, Guid tenantId,
        byte[] storedContent, ISaasUsageMeter meter, CancellationToken ct)
    {
        var destination = Resolve(root, storageKey);
        var reservation = await meter.ReserveStorageAsync(tenantId, providerCode, storageKey, storedContent.LongLength, ct);
        var temp = destination + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            await File.WriteAllBytesAsync(temp, storedContent, ct);
            File.Move(temp, destination, overwrite: true);
        }
        catch
        {
            TryDelete(temp);
            await meter.ReleaseStorageReservationAsync(reservation, CancellationToken.None);
            throw;
        }
    }

    public static async Task DeleteAsync(string root, string storageKey, string providerCode,
        ISaasUsageMeter meter, CancellationToken ct)
    {
        var normalized = storageKey.Replace('\\', '/');
        var tenantPart = normalized.Split('/', 2)[0];
        if (!Guid.TryParseExact(tenantPart, "N", out var tenantId))
            throw new InvalidOperationException("Private storage key does not contain a valid tenant scope.");
        var path = Resolve(root, storageKey);
        ct.ThrowIfCancellationRequested();
        if (File.Exists(path)) File.Delete(path);
        await meter.RemoveStorageArtifactAsync(tenantId, providerCode, normalized, ct);
    }

    public static string Resolve(string root, string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey) || Path.IsPathRooted(storageKey) || storageKey.Contains(':'))
            throw new InvalidOperationException("Invalid private artifact storage key.");
        var fullRoot = Path.GetFullPath(root);
        var normalized = storageKey.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        var path = Path.GetFullPath(Path.Combine(fullRoot, normalized));
        if (!path.StartsWith(fullRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Artifact path escaped private storage.");
        return path;
    }

    public static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
