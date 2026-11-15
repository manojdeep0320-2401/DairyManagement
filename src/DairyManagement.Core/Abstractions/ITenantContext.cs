namespace DairyManagement.Core.Abstractions;

/// <summary>Tenant identity comes from the authenticated principal, never request data.</summary>
public interface ITenantContext
{
    string? UserId { get; }
    Guid? TenantId { get; }
    bool IsPlatformAdmin { get; }
    bool IsCollector => false;
    bool IsOwner => false;
    bool IsManager => false;
    bool IsChillingCentreOperator => false;
    bool IsWorker => false;
    bool IsSupervisor => false;
    bool IsVeterinarian => false;
}

