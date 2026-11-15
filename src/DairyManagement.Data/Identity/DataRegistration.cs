using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Farmers;
using DairyManagement.Data.Analytics;
using DairyManagement.Data.Operations;
using DairyManagement.Data.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DairyManagement.Data.Identity;

public static class DataRegistration
{
    public static IServiceCollection AddDairyData(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connection));
        var dataProtectionKeyPath = Path.GetFullPath(configuration["BankPayments:DataProtectionKeyPath"]
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DairyManagement", "data-protection-keys"));
        Directory.CreateDirectory(dataProtectionKeyPath);
        services.AddDataProtection().SetApplicationName("DairyManagement")
            .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeyPath));
        services.AddIdentityCore<ApplicationUser>(options =>
        {
            // Keep Identity's EF model aligned with the existing migrations; passkey schema v3
            // requires a separate database migration and isn't enabled by this application.
            options.Stores.SchemaVersion = IdentitySchemaVersions.Version2;
            options.Password.RequiredLength = 12;
            options.Password.RequireDigit = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireNonAlphanumeric = true;
            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.User.RequireUniqueEmail = true;
            options.SignIn.RequireConfirmedEmail = false;
        })
        .AddRoles<ApplicationRole>()
        .AddEntityFrameworkStores<ApplicationDbContext>()
        .AddSignInManager()
        .AddDefaultTokenProviders();
        services.AddScoped<IUserClaimsPrincipalFactory<ApplicationUser>, ApplicationClaimsPrincipalFactory>();
        services.AddHttpContextAccessor();
        services.AddScoped<ITenantContext, CurrentTenantContext>();
        services.AddScoped<IUserManagementService, UserManagementService>();
        services.AddScoped<IFarmerManagementService, FarmerManagementService>();
        services.AddScoped<IFarmerWorkbookService, FarmerWorkbookService>();
        services.AddScoped<ICollectorService, CollectorService>();
        services.AddScoped<IRouteService, RouteService>();
        services.AddScoped<IVillageService, VillageService>();
        services.AddScoped<ICollectorRouteAssignmentService, CollectorRouteAssignmentService>();
        services.AddScoped<IMilkCollectionService, MilkCollectionService>();
        services.AddScoped<ILivestockService, LivestockService>();
        services.AddScoped<IMilkQualityConfigurationService, MilkQualityConfigurationService>();
        services.AddScoped<IMilkQualityService, MilkQualityService>();
        services.AddScoped<IMilkCollectionSyncService, MilkCollectionSyncService>();
        services.AddScoped<IMilkCollectionCorrectionService, MilkCollectionCorrectionService>();
        services.AddScoped<ITenantMilkCollectionPermissionService, TenantMilkCollectionPermissionService>();
        services.AddScoped<ISecurityComplianceService, SecurityComplianceService>();
        services.AddScoped<IComplianceEvidenceStorage, FileComplianceEvidenceStorage>();
        services.AddScoped<IMilkCollectionAdjustmentService, MilkCollectionAdjustmentService>();
        services.AddScoped<ILocationRetentionService, LocationRetentionService>();
        services.AddScoped<IWorkerAttendanceLocationRetentionService, WorkerAttendanceLocationRetentionService>();
        services.AddScoped<IRateChartService, MilkRateChartService>();
        services.AddScoped<IMilkRateChartWorkbookService, MilkRateChartWorkbookService>();
        services.AddScoped<IPendingMilkPricingService, PendingMilkPricingService>();
        services.AddScoped<IFarmerLedgerService, FarmerLedgerService>();
        services.AddScoped<IFarmerSettlementService, FarmerSettlementService>();
        services.AddScoped<IFarmerAdvanceService, FarmerAdvanceService>();
        services.AddScoped<IFarmerAdvanceRecoveryService, FarmerAdvanceRecoveryService>();
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<IChillingCentreService, ChillingCentreService>();
        services.AddScoped<IChillingOperationsService, ChillingOperationsService>();
        services.AddScoped<IDistributionService, DistributionService>();
        services.AddScoped<ISaasUsageMeter, SaasUsageMeter>();
        services.AddScoped<IDistributionArtifactStorage, DistributionArtifactStorage>();
        services.AddScoped<IWorkerWorkforceService, WorkerWorkforceService>();
        services.AddScoped<IFarmerCreditRecoveryService, FarmerCreditRecoveryService>();
        services.AddScoped<IExpenseManagementService, ExpenseManagementService>();
        services.AddScoped<IExpenseDocumentStorage, FileExpenseDocumentStorage>();
        services.AddSingleton<IExpenseMalwareScanner, ClamAvExpenseMalwareScanner>();
        services.AddScoped<IBankPaymentManagementService, BankPaymentManagementService>();
        services.AddScoped<IBankPaymentArtifactStorage, BankPaymentArtifactStorage>();
        services.AddSingleton<BankAccountCipher>();
        services.AddScoped<IFarmerPortalTenantWriteScope, FarmerPortalTenantWriteScope>();
        services.AddScoped<ISaasTenantWriteScope, SaasTenantWriteScope>();
        services.AddSingleton<IFarmerPortalOtpHasher, FarmerPortalOtpHasher>();
        services.AddSingleton<IFarmerPortalSmsProvider, ConfiguredFarmerPortalSmsProvider>();
        services.AddScoped<IFarmerPortalAuthenticationService, FarmerPortalAuthenticationService>();
        services.AddScoped<IFarmerPortalQueryService, FarmerPortalQueryService>();
        services.AddScoped<IFarmerLivestockPortalQueryService, FarmerLivestockPortalQueryService>();
        services.AddScoped<IAnimalHealthArtifactStorage, AnimalHealthArtifactStorage>();
        services.AddScoped<IFarmerPortalSupportService, FarmerPortalSupportService>();
        services.AddScoped<ISaasBillingService, SaasBillingService>();
        services.AddScoped<IPlatformSaasService, PlatformSaasService>();
        services.AddScoped<ISaasProvisioningMessageSender, SaasProvisioningMessageSender>();
        services.AddSingleton<ISaasBillingNotifier, SmtpSaasBillingNotifier>();
        services.AddHttpClient<IPaymentGateway, RazorpayPaymentGateway>(client =>
        {
            client.BaseAddress = new Uri("https://api.razorpay.com/v1/");
            client.Timeout = TimeSpan.FromSeconds(20);
        });
        services.AddHostedService<SaasLifecycleWorker>();
        services.AddHostedService<FarmerPortalOutboxWorker>();
        services.AddScoped<IFarmerPortalSlipStorage, FarmerPortalSlipStorage>();
        services.AddSingleton<IFarmerPortalSlipRenderer, FarmerPortalSlipRenderer>();
        services.AddScoped<ISettlementDeductionCoordinator, SettlementDeductionCoordinator>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IAnalyticsReportService, AnalyticsReportService>();
        services.AddScoped<IReportExportService, ReportExportService>();
        services.AddScoped<IMilkRateCalculator, MilkRateCalculator>();
        services.AddHostedService<MilkCollectionLocationRetentionWorker>();
        services.AddHostedService<WorkerAttendanceLocationRetentionWorker>();
        services.AddHostedService<BankPaymentArtifactRetentionWorker>();
        services.AddHostedService<RecurringExpenseDraftWorker>();
        services.AddScoped<IPasswordResetEmailSender, SmtpPasswordResetEmailSender>();
        services.AddScoped<IRoleSeeder, RoleSeeder>();
        services.AddScoped<IIdentityBootstrapper, IdentityBootstrapper>();
        return services;
    }
}

public interface IRoleSeeder { Task SeedAsync(CancellationToken cancellationToken = default); }

public sealed class RoleSeeder(RoleManager<ApplicationRole> roles) : IRoleSeeder
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var descriptions = new Dictionary<string, string>
        {
            [DairyRoles.SuperAdmin] = "Platform administration",
            [DairyRoles.Owner] = "Dairy owner",
            [DairyRoles.Manager] = "Dairy operations manager",
            [DairyRoles.Collector] = "Milk collection route user",
            [DairyRoles.ChillingCentreOperator] = "Assigned chilling centre operator",
            [DairyRoles.Worker] = "Worker self-service access",
            [DairyRoles.Supervisor] = "Assigned workforce supervisor",
            [DairyRoles.FarmerPortal] = "Farmer self-service portal account",
            [DairyRoles.Veterinarian] = "Veterinary professional"
        };
        foreach (var (name, description) in descriptions)
        {
            if (!await roles.RoleExistsAsync(name))
            {
                var result = await roles.CreateAsync(new ApplicationRole { Name = name, Description = description });
                if (!result.Succeeded) throw new InvalidOperationException($"Unable to seed role {name}: {string.Join(", ", result.Errors.Select(x => x.Code))}");
            }
        }
    }
}


