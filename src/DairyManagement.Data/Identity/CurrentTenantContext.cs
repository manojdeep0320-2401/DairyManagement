using System.Security.Claims;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Security;
using Microsoft.AspNetCore.Http;

namespace DairyManagement.Data.Identity;

public sealed class CurrentTenantContext(IHttpContextAccessor accessor) : ITenantContext
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;
    public string? UserId => User?.FindFirstValue(ClaimTypes.NameIdentifier) ?? User?.FindFirstValue("sub");
    public bool IsPlatformAdmin => User?.IsInRole(DairyRoles.SuperAdmin) == true;
    public bool IsCollector => User?.IsInRole(DairyRoles.Collector) == true;
    public bool IsOwner => User?.IsInRole(DairyRoles.Owner) == true;
    public bool IsManager => User?.IsInRole(DairyRoles.Manager) == true;
    public bool IsChillingCentreOperator => User?.IsInRole(DairyRoles.ChillingCentreOperator) == true;
    public bool IsWorker => User?.IsInRole(DairyRoles.Worker) == true;
    public bool IsSupervisor => User?.IsInRole(DairyRoles.Supervisor) == true;
    public bool IsVeterinarian => User?.IsInRole(DairyRoles.Veterinarian) == true;
    public Guid? TenantId => Guid.TryParse(User?.FindFirstValue("tenantid"), out var value) ? value : null;
}

