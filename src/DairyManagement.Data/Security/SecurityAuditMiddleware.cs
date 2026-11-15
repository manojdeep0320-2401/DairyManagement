using System.Security.Claims;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace DairyManagement.Data.Security;

public sealed class SecurityAuditMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ISecurityComplianceService security, ILogger<SecurityAuditMiddleware> logger)
    {
        await next(context);
        if (context.Response.StatusCode != StatusCodes.Status403Forbidden || context.User.Identity?.IsAuthenticated != true) return;
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
        var tenantId = Guid.TryParse(context.User.FindFirstValue("tenantid"), out var id) ? id : (Guid?)null;
        try
        {
            await security.RecordSecurityEventAsync(new RecordSecurityEventCommand(tenantId, userId,
                "Authorization.Denied", "Denied", SecuritySeverity.Medium, userId), context.RequestAborted);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning("Security denial event could not be persisted for the current request.");
        }
    }
}
