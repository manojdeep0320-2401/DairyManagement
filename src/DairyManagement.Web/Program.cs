using DairyManagement.Core.Security;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Data.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddAntiforgery(options => options.HeaderName = "RequestVerificationToken");
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.AddControllersWithViews(options => options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()))
    .AddViewLocalization(LanguageViewLocationExpanderFormat.Suffix)
    .AddDataAnnotationsLocalization();
builder.Services.AddDairyData(builder.Configuration);
builder.Services.AddScoped<TenantAccountCookieEvents>();
builder.Services.AddScoped<FarmerPortalCookieEvents>();
builder.Services.AddRateLimiter(options => options.AddPolicy("farmer-portal-otp", context =>
    RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ =>
        new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromHours(1), QueueLimit = 0, AutoReplenishment = true })));
builder.Services.AddRateLimiter(options => options.AddPolicy("saas-provisioning", context =>
    RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ =>
        new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromHours(1), QueueLimit = 0, AutoReplenishment = true })));
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    var cultures = new[] { "en-IN", "hi-IN", "gu-IN" }.Select(CultureInfo.GetCultureInfo).ToList();
    options.DefaultRequestCulture = new RequestCulture("en-IN");
    options.SupportedCultures = cultures;
    options.SupportedUICultures = cultures;
    options.RequestCultureProviders.Insert(0, new CustomRequestCultureProvider(context =>
    {
        var culture = context.User.FindFirst("farmerculture")?.Value;
        return Task.FromResult<ProviderCultureResult?>(culture is "en-IN" or "hi-IN" or "gu-IN" ? new ProviderCultureResult(culture) : null);
    }));
});
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddCookie(IdentityConstants.ApplicationScheme, options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "DairyManagement.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        options.SlidingExpiration = true;
        options.EventsType = typeof(TenantAccountCookieEvents);
    })
    .AddCookie(FarmerPortalCookieDefaults.Scheme, options =>
    {
        options.LoginPath = "/FarmerPortal/Login";
        options.AccessDeniedPath = "/FarmerPortal/Login";
        options.Cookie.Name = "DairyManagement.FarmerPortal";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(12);
        options.SlidingExpiration = true;
        options.EventsType = typeof(FarmerPortalCookieEvents);
    });
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(2));
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    options.AddPolicy(DairyPolicies.ManageUsers, policy => policy.RequireRole(DairyRoles.Owner));
    options.AddPolicy(DairyPolicies.ManageTenants, policy => policy.RequireRole(DairyRoles.SuperAdmin).RequireClaim("platformmfa", "true"));
    options.AddPolicy(DairyPolicies.PlatformAdmin, policy => policy.RequireRole(DairyRoles.SuperAdmin).RequireClaim("platformmfa", "true"));
    options.AddPolicy(DairyPolicies.ManageFarmers, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ManageCollectors, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ManageRoutes, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ManageVillages, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ManageAssignments, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.CreateMilkCollections, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager, DairyRoles.Collector));
    options.AddPolicy(DairyPolicies.ViewMilkCollections, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager, DairyRoles.Collector));
    options.AddPolicy(DairyPolicies.ManageMilkCollectionSettings, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.CorrectMilkCollections, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ReviewMilkCollectionCorrections, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ApproveMilkCollectionCorrections, policy => policy.RequireRole(DairyRoles.Owner));
    options.AddPolicy(DairyPolicies.ManageMilkRateCharts, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ViewFarmerLedger, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ManageFarmerSettlements, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ManageFarmerAdvances, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ManageInventory, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ManageExpenses, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ManageQualitySettings, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ViewQualitySettings, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.RecordFarmerPayments, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ViewDashboard, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager, DairyRoles.Collector));
    options.AddPolicy(DairyPolicies.ViewReports, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ExportReports, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.AccessChillingCentres, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager, DairyRoles.ChillingCentreOperator));
    options.AddPolicy(DairyPolicies.AccessWorkforce, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager, DairyRoles.Supervisor, DairyRoles.Worker, DairyRoles.Collector));
    options.AddPolicy(DairyPolicies.ViewDistribution, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager, DairyRoles.Worker, DairyRoles.Supervisor));
    options.AddPolicy(DairyPolicies.ManageDistribution, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ManageDistributionDispatch, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager, DairyRoles.Supervisor));
    options.AddPolicy(DairyPolicies.ApproveDistributionDispatch, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ConfirmDistributionDelivery, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager, DairyRoles.Worker));
    options.AddPolicy(DairyPolicies.ManageDistributionReturns, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager, DairyRoles.Worker));
    options.AddPolicy(DairyPolicies.ManageDistributionFinance, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.ViewLivestock, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager, DairyRoles.Veterinarian));
    options.AddPolicy(DairyPolicies.ManageLivestock, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager, DairyRoles.Veterinarian));
    options.AddPolicy(DairyPolicies.ConfirmLivestockClinicalRecord, policy => policy.RequireRole(DairyRoles.Veterinarian));
    options.AddPolicy(DairyPolicies.ClearLivestockWithdrawal, policy => policy.RequireRole(DairyRoles.Veterinarian));
});

var app = builder.Build();
if (!app.Environment.IsDevelopment()) { app.UseExceptionHandler("/Home/Error"); app.UseHsts(); }
app.UseHttpsRedirection();
var staticContentTypes = new FileExtensionContentTypeProvider();
staticContentTypes.Mappings[".webmanifest"] = "application/manifest+json";
app.UseStaticFiles(new StaticFileOptions { ContentTypeProvider = staticContentTypes });
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseRequestLocalization();
app.UseMiddleware<DairyManagement.Data.Security.SecurityAuditMiddleware>();
app.UseAuthorization();
app.UseMiddleware<SaasAccessMiddleware>();
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
if (builder.Configuration.GetValue<bool>("ApplyMigrations"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await db.Database.MigrateAsync();
    return;
}
if (builder.Configuration.GetValue<bool>("SeedDemoTenant"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    const string demoTenantCode = "DEMO001";
    if (!await db.Tenants.AnyAsync(tenant => tenant.TenantCode == demoTenantCode))
    {
        var now = DateTimeOffset.UtcNow;
        var tenant = new Tenant
        {
            DairyName = "Demo Dairy Cooperative",
            TenantCode = demoTenantCode,
            OwnerName = "Demo Owner",
            MobileNumber = "0000000000",
            Email = "demo@example.invalid",
            Address = "Sample address",
            Village = "Demo Village",
            District = "Demo District",
            State = "Demo State",
            CreatedAt = now,
            LedgerGoLiveAtUtc = now
        };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        Console.WriteLine($"Inserted demo tenant {demoTenantCode}.");
    }
    else
    {
        Console.WriteLine($"Demo tenant {demoTenantCode} already exists.");
    }
    return;
}
if (builder.Configuration.GetValue<bool>("SeedRoles"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<IRoleSeeder>().SeedAsync();
    return;
}
if (builder.Configuration.GetValue<bool>("BootstrapSuperAdmin"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<IIdentityBootstrapper>().CreateInitialSuperAdminAsync();
    return;
}
app.Run();



