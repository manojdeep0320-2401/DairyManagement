namespace DairyManagement.Core.Abstractions;

public interface IDistributionArtifactStorage
{
    Task<string> StoreAsync(Guid tenantId, Guid artifactId, byte[] content, CancellationToken cancellationToken);
    Task<byte[]?> ReadAsync(string storageKey, CancellationToken cancellationToken);
    Task DeleteAsync(string storageKey, CancellationToken cancellationToken);
}
