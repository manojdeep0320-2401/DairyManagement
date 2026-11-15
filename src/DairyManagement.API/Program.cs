using System.Security.Claims;
using System.Text;
using DairyManagement.API.Services;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddDairyData(builder.Configuration);
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddRateLimiter(options => options.AddPolicy("farmer-portal-otp", context =>
    RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ =>
        new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromHours(1), QueueLimit = 0, AutoReplenishment = true })));
builder.Services.AddRateLimiter(options => options.AddPolicy("saas-provisioning", context =>
    RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ =>
        new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromHours(1), QueueLimit = 0, AutoReplenishment = true })));
var signingKey = builder.Configuration["Jwt:SigningKey"];
if (string.IsNullOrWhiteSpace(signingKey) || signingKey.Length < 32)
    throw new InvalidOperationException("Configure Jwt:SigningKey with at least 32 characters using user-secrets or a deployment secret.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "DairyManagement.API",
        ValidateAudience = true, ValidAudience = builder.Configuration["Jwt:Audience"] ?? "DairyManagement.Clients",
        ValidateLifetime = true, ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
        ClockSkew = TimeSpan.FromSeconds(30), NameClaimType = ClaimTypes.Name, RoleClaimType = ClaimTypes.Role
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
            var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
            var user = id is null ? null : await userManager.FindByIdAsync(id);
            var valid = user is { IsActive: true };
            var farmerRole = context.Principal?.IsInRole(DairyRoles.FarmerPortal) == true;
            var portalSessionClaim = context.Principal?.FindFirstValue("portalSessionId");
            if (valid && farmerRole)
            {
                var portal = context.HttpContext.RequestServices.GetRequiredService<IFarmerPortalAuthenticationService>();
                if (!Guid.TryParse(portalSessionClaim, out var sessionId)) valid = false;
                else
                {
                    valid = await portal.ValidateSessionAsync(sessionId, user!.Id, context.HttpContext.RequestAborted);
                    if (valid)
                    {
                        var resolved = await portal.GetContextAsync(sessionId, false, context.HttpContext.RequestAborted);
                        valid = Guid.TryParse(context.Principal?.FindFirstValue("portalAccountId"), out var accountId)
                            && accountId == resolved.PortalAccountId
                            && ParseClaimGuid(context, "membershipid") == resolved.MembershipId
                            && ParseClaimGuid(context, "tenantid") == resolved.TenantId
                            && ParseClaimGuid(context, "farmerid") == resolved.FarmerId;
                    }
                }
            }
            else if (portalSessionClaim is not null) valid = false;
            if (valid && user!.TenantId is Guid tenantId)
                valid = await db.Tenants.AnyAsync(x => x.Id == tenantId && x.IsActive, context.HttpContext.RequestAborted);
            if (!valid) context.Fail("Account is inactive.");
        }
    };
});
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(DairyPolicies.ManageUsers, policy => policy.RequireRole(DairyRoles.Owner));
    options.AddPolicy(DairyPolicies.ManageTenants, policy => policy.RequireRole(DairyRoles.SuperAdmin).RequireClaim("platformmfa", "true"));
    options.AddPolicy(DairyPolicies.PlatformAdmin, policy => policy.RequireRole(DairyRoles.SuperAdmin).RequireClaim("platformmfa", "true"));
    options.AddPolicy(DairyPolicies.ManageFarmers, policy => policy.RequireRole(DairyRoles.Owner, DairyRoles.Manager));
    options.AddPolicy(DairyPolicies.AccessTenant, policy => policy.RequireRole(DairyRoles.SuperAdmin, DairyRoles.Owner, DairyRoles.Manager, DairyRoles.Collector));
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
app.UseExceptionHandler();
if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.UseHttpsRedirection();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<DairyManagement.Data.Security.SecurityAuditMiddleware>();
app.UseAuthorization();
app.UseMiddleware<SaasAccessMiddleware>();
app.MapControllers();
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

static Guid? ParseClaimGuid(TokenValidatedContext context, string claimType)
    => Guid.TryParse(context.Principal?.FindFirstValue(claimType), out var value) ? value : null;

public partial class Program { }


