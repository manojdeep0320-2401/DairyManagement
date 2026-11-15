namespace DairyManagement.Core.Abstractions;

public interface IComplianceEvidenceStorage
{
    Task<string> SaveAsync(Guid tenantId, Guid evidenceId, Stream content, CancellationToken cancellationToken);
    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken);
    Task DeleteAsync(string storageKey, CancellationToken cancellationToken);
}
