using DairyManagement.Core.Contracts;

namespace DairyManagement.Core.Abstractions;

public interface IFarmerWorkbookService
{
    Task<FarmerImportSummary> ImportAsync(Stream workbook, CancellationToken cancellationToken);
    Task<byte[]> ExportAsync(string? search, string? village, bool? isActive, CancellationToken cancellationToken);
    byte[] CreateTemplate();
}
