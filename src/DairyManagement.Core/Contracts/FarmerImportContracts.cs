namespace DairyManagement.Core.Contracts;

public sealed record FarmerImportRowError(int RowNumber, string Message);

public sealed record FarmerImportSummary(
    int ImportedCount,
    int DuplicateCount,
    int FailedCount,
    int SkippedCount,
    int TotalDataRows,
    IReadOnlyList<FarmerImportRowError> Errors,
    bool HasMoreErrors);
