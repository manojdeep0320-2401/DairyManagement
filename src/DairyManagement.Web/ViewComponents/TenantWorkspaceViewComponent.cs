using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace DairyManagement.Web.ViewComponents;

public sealed class TenantWorkspaceViewComponent(ApplicationDbContext db, ITenantContext tenantContext,
    ILogger<TenantWorkspaceViewComponent> logger) : ViewComponent
{
    public const string FeatureAccessItemKey = "DairyFlow.TenantFeatureAccess";

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var cancellationToken = HttpContext.RequestAborted;
        if (HttpContext.User.Identity?.IsAuthenticated != true)
        {
            HttpContext.Items[FeatureAccessItemKey] = TenantNavigationFeatureAccess.Closed;
            return Content(string.Empty);
        }

        if (tenantContext.TenantId is not Guid tenantId)
        {
            HttpContext.Items[FeatureAccessItemKey] = TenantNavigationFeatureAccess.Closed;
            return Content(string.Empty);
        }

        try
        {
            var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
                .Where(tenant => tenant.Id == tenantId)
                .Select(tenant => new TenantWorkspaceSnapshot(tenant.DairyName, tenant.TenantCode,
                    tenant.SubscriptionEnforcementEnabled))
                .SingleOrDefaultAsync(cancellationToken);

            if (tenant is null)
            {
                HttpContext.Items[FeatureAccessItemKey] = TenantNavigationFeatureAccess.Closed;
                return Content(string.Empty);
            }

            var access = await ResolveFeatureAccessAsync(tenantId, tenant.SubscriptionEnforcementEnabled, cancellationToken);
            HttpContext.Items[FeatureAccessItemKey] = access;
            var workspace = new TenantWorkspaceDisplay(tenant.DairyName, tenant.TenantCode);
            return View(workspace);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            HttpContext.Items[FeatureAccessItemKey] = TenantNavigationFeatureAccess.Closed;
            logger.LogDebug(exception, "The current dairy label could not be loaded for the application header.");
            return Content(string.Empty);
        }
    }

    private async Task<TenantNavigationFeatureAccess> ResolveFeatureAccessAsync(Guid tenantId,
        bool subscriptionEnforcementEnabled, CancellationToken cancellationToken)
    {
        if (!subscriptionEnforcementEnabled)
            return TenantNavigationFeatureAccess.Open;

        var subscription = await db.TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId)
            .OrderByDescending(row => row.StartedAtUtc)
            .Select(row => new { row.State, row.CurrentPeriodEndAtUtc, row.GraceEndsAtUtc, row.CancelledAtUtc })
            .FirstOrDefaultAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var readOnly = subscription is null
            || subscription.State is SubscriptionState.Expired or SubscriptionState.Suspended
            || (subscription.State == SubscriptionState.Trialing && (subscription.CurrentPeriodEndAtUtc is null || subscription.CurrentPeriodEndAtUtc <= now))
            || ((subscription.State is SubscriptionState.PastDue or SubscriptionState.GracePeriod)
                && (subscription.GraceEndsAtUtc is null || subscription.GraceEndsAtUtc <= now))
            || (subscription.State == SubscriptionState.Cancelled && (subscription.CancelledAtUtc is null || subscription.CancelledAtUtc <= now));

        // Read-only subscriptions keep their existing GET pages available, matching SaasAccessMiddleware.
        if (readOnly)
            return TenantNavigationFeatureAccess.Open;

        var snapshots = await db.TenantEntitlementSnapshots.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId)
            .Select(row => new { row.FeatureSnapshotJson, row.EffectiveFromUtc, row.EffectiveToUtc })
            .ToListAsync(cancellationToken);
        var featureJson = snapshots.Where(row => row.EffectiveFromUtc <= now
                && (row.EffectiveToUtc is null || row.EffectiveToUtc > now))
            .OrderByDescending(row => row.EffectiveFromUtc)
            .Select(row => row.FeatureSnapshotJson)
            .FirstOrDefault();
        var features = featureJson is null
            ? null
            : JsonSerializer.Deserialize<Dictionary<string, bool>>(featureJson);

        return new TenantNavigationFeatureAccess(true, false, features);
    }
}

public sealed record TenantWorkspaceSnapshot(string DairyName, string TenantCode, bool SubscriptionEnforcementEnabled);
public sealed record TenantWorkspaceDisplay(string DairyName, string TenantCode);

public sealed record TenantNavigationFeatureAccess(bool IsEnforced, bool IsSubscriptionReadOnly,
    IReadOnlyDictionary<string, bool>? Features)
{
    public static TenantNavigationFeatureAccess Open { get; } = new(false, false, null);
    public static TenantNavigationFeatureAccess Closed { get; } = new(true, false, new Dictionary<string, bool>());

    public bool Allows(string featureCode)
        => !IsEnforced || IsSubscriptionReadOnly
           || (Features is not null && Features.TryGetValue(featureCode.ToUpperInvariant(), out var enabled) && enabled);
}
