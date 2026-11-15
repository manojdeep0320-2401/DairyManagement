using System.Net.Sockets;
using System.Text;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.Extensions.Configuration;

namespace DairyManagement.Data.Operations;

/// <summary>Writes receipt content to a private application data directory; keys are opaque and never public URLs.</summary>
public sealed class FileExpenseDocumentStorage(IConfiguration configuration, ISaasUsageMeter meter) : IExpenseDocumentStorage
{
    private string Root => Path.GetFullPath(configuration["Expenses:DocumentStorageRoot"]
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DairyManagement", "expense-documents"));

    public async Task<string> StoreAsync(Guid tenantId, Guid expenseId, Guid attachmentId, Stream content, CancellationToken ct)
    {
        var key = $"{tenantId:N}/{expenseId:N}/{attachmentId:N}.bin";
        await meter.EnsureStorageBaselineAsync(tenantId, ct);
        var path = Resolve(key); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp-" + Guid.NewGuid().ToString("N");
        SaasStorageReservation? reservation = null;
        try
        {
            await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920,
                FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                await content.CopyToAsync(output, ct); await output.FlushAsync(ct);
            }
            reservation = await meter.ReserveStorageAsync(tenantId, "EXPENSE", key, new FileInfo(temp).Length, ct);
            File.Move(temp, path, overwrite: false);
            return key;
        }
        catch
        {
            SaasMeteredArtifactWriter.TryDelete(temp);
            if (reservation is not null) await meter.ReleaseStorageReservationAsync(reservation, CancellationToken.None);
            throw;
        }
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested(); var path = Resolve(storageKey);
        Stream? result = File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan) : null;
        return Task.FromResult(result);
    }

    private string Resolve(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || Path.IsPathRooted(key) || key.Contains(':')) throw new InvalidOperationException("Invalid receipt storage key.");
        var normalized = key.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        var path = Path.GetFullPath(Path.Combine(Root, normalized));
        var rootPrefix = Root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Receipt storage key escaped private storage.");
        return path;
    }
}

/// <summary>ClamAV clamd INSTREAM adapter. Missing/unreachable scanner is reported as unavailable, never as clean.</summary>
public sealed class ClamAvExpenseMalwareScanner(IConfiguration configuration) : IExpenseMalwareScanner
{
    public async Task<ExpenseDocumentScanStatus> ScanAsync(Stream content, CancellationToken ct)
    {
        var host = configuration["Expenses:ClamAv:Host"];
        if (string.IsNullOrWhiteSpace(host) || !int.TryParse(configuration["Expenses:ClamAv:Port"], out var port) || port is < 1 or > 65535)
            return ExpenseDocumentScanStatus.ScanUnavailable;
        try
        {
            using var client = new TcpClient(); using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(12)); await client.ConnectAsync(host, port, timeout.Token);
            await using var network = client.GetStream(); var command = Encoding.ASCII.GetBytes("zINSTREAM\0"); await network.WriteAsync(command, timeout.Token);
            var buffer = new byte[8192];
            while (true)
            {
                var read = await content.ReadAsync(buffer, timeout.Token); if (read == 0) break;
                var size = BitConverter.GetBytes(System.Net.IPAddress.HostToNetworkOrder(read)); await network.WriteAsync(size, timeout.Token);
                await network.WriteAsync(buffer.AsMemory(0, read), timeout.Token);
            }
            await network.WriteAsync(new byte[4], timeout.Token); await network.FlushAsync(timeout.Token);
            var response = new byte[1024]; var count = await network.ReadAsync(response, timeout.Token);
            if (count == 0) return ExpenseDocumentScanStatus.ScanUnavailable;
            var result = Encoding.UTF8.GetString(response, 0, count);
            if (result.Contains("OK", StringComparison.OrdinalIgnoreCase)) return ExpenseDocumentScanStatus.Clean;
            if (result.Contains("FOUND", StringComparison.OrdinalIgnoreCase)) return ExpenseDocumentScanStatus.Infected;
            return ExpenseDocumentScanStatus.ScanUnavailable;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return ExpenseDocumentScanStatus.ScanUnavailable; }
        catch (SocketException) { return ExpenseDocumentScanStatus.ScanUnavailable; }
        catch (IOException) { return ExpenseDocumentScanStatus.ScanUnavailable; }
    }
}
