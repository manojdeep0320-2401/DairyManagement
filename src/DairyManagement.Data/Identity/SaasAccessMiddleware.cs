using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DairyManagement.Data.Identity;

/// <summary>Applies the same subscription read-only policy to MVC and API tenant requests.</summary>
public sealed class SaasAccessMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext, ApplicationDbContext db)
    {
        var tenantId = tenantContext.TenantId;
        if (tenantId is null || tenantContext.IsPlatformAdmin || context.User.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.Id == tenantId.Value)
            .Select(x => new { x.IsActive, x.SubscriptionEnforcementEnabled })
            .SingleOrDefaultAsync(context.RequestAborted);
        if (tenant is null || !tenant.IsActive)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        if (!tenant.SubscriptionEnforcementEnabled)
        {
            await next(context);
            return;
        }

        var subscription = await db.TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.TenantId == tenantId.Value)
            .OrderByDescending(x => x.StartedAtUtc)
            .Select(x => new { x.State, x.CurrentPeriodEndAtUtc, x.GraceEndsAtUtc, x.CancelledAtUtc })
            .FirstOrDefaultAsync(context.RequestAborted);
        var now = DateTimeOffset.UtcNow;
        var restricted = subscription is null
            || subscription.State is SubscriptionState.Expired or SubscriptionState.Suspended
            || (subscription.State == SubscriptionState.Trialing && (subscription.CurrentPeriodEndAtUtc is null || subscription.CurrentPeriodEndAtUtc <= now))
            || ((subscription.State is SubscriptionState.PastDue or SubscriptionState.GracePeriod)
                && (subscription.GraceEndsAtUtc is null || subscription.GraceEndsAtUtc <= now))
            || (subscription.State == SubscriptionState.Cancelled && (subscription.CancelledAtUtc is null || subscription.CancelledAtUtc <= now));

        if (!restricted || IsBillingOrAccountPath(context.Request.Path))
        {
            if (!restricted && context.GetEndpoint()?.Metadata.GetMetadata<SaasFeatureAttribute>() is { } requiredFeature)
            {
                var currentSnapshots = await db.TenantEntitlementSnapshots.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.TenantId == tenantId.Value).Select(x => new { x.FeatureSnapshotJson, x.EffectiveFromUtc, x.EffectiveToUtc })
                    .ToListAsync(context.RequestAborted);
                var featureJson = currentSnapshots.Where(x => x.EffectiveFromUtc <= now
                        && (x.EffectiveToUtc is null || x.EffectiveToUtc > now))
                    .OrderByDescending(x => x.EffectiveFromUtc).Select(x => x.FeatureSnapshotJson).FirstOrDefault();
                var features = featureJson is null ? null : JsonSerializer.Deserialize<Dictionary<string, bool>>(featureJson);
                if (features is null || !features.TryGetValue(requiredFeature.FeatureCode, out var enabled) || !enabled)
                {
                    if (context.Request.Path.StartsWithSegments("/api"))
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        await context.Response.WriteAsJsonAsync(new { code = "plan_feature_unavailable", feature = requiredFeature.FeatureCode }, context.RequestAborted);
                    }
                    else context.Response.Redirect($"/Saas/Plans?feature={Uri.EscapeDataString(requiredFeature.FeatureCode)}");
                    return;
                }
            }
            var usageMeter = context.RequestServices.GetService<ISaasUsageMeter>();
            if (!restricted && usageMeter is not null && IsTenantBusinessApiPath(context.Request.Path)
                && !await usageMeter.TryConsumeApiRequestAsync(tenantId.Value, context.RequestAborted))
            {
                context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await context.Response.WriteAsJsonAsync(new
                {
                    code = "plan_api_quota_exceeded",
                    message = "This dairy has reached its monthly API request limit. Contact the platform administrator to review the plan."
                }, context.RequestAborted);
                return;
            }
            await next(context);
            return;
        }

        if (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method) || HttpMethods.IsOptions(context.Request.Method))
        {
            await next(context);
            return;
        }

        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = StatusCodes.Status423Locked;
            await context.Response.WriteAsJsonAsync(new
            {
                code = "subscription_read_only",
                message = "This dairy workspace is in read-only mode. Open billing to renew the subscription."
            }, context.RequestAborted);
            return;
        }

        context.Response.Redirect("/Saas/Billing?restricted=1");
    }

    private static bool IsBillingOrAccountPath(PathString path)
        => path.StartsWithSegments("/Saas", StringComparison.OrdinalIgnoreCase)
           || path.StartsWithSegments("/api/v1/saas", StringComparison.OrdinalIgnoreCase)
           || path.Equals("/Account/Logout", StringComparison.OrdinalIgnoreCase)
           || path.Equals("/Account/Profile", StringComparison.OrdinalIgnoreCase)
           || path.Equals("/Account/ChangePassword", StringComparison.OrdinalIgnoreCase)
           || path.Equals("/api/v1/auth/logout", StringComparison.OrdinalIgnoreCase)
           || path.Equals("/api/v1/auth/change-password", StringComparison.OrdinalIgnoreCase);

    private static bool IsTenantBusinessApiPath(PathString path)
        => path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
           && !path.StartsWithSegments("/api/v1/saas", StringComparison.OrdinalIgnoreCase)
           && !path.StartsWithSegments("/api/v1/platform", StringComparison.OrdinalIgnoreCase)
           && !path.StartsWithSegments("/api/v1/auth", StringComparison.OrdinalIgnoreCase);
}
