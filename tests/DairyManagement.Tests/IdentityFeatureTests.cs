using System.Security.Claims;
using System.Text;
using DairyManagement.API.Services;
using DairyManagement.API.Controllers;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using Xunit;

namespace DairyManagement.Tests;

public sealed class IdentityFeatureTests
{
    [Fact]
    public void Tenant_context_uses_signed_principal_claims_not_request_headers()
    {
        var tenantId = Guid.NewGuid();
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Tenant-Id"] = Guid.NewGuid().ToString();
        context.User = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, "user-1"),
            new Claim("tenantid", tenantId.ToString()),
            new Claim(ClaimTypes.Role, DairyRoles.Owner)
        ], "test"));
        var tenant = new CurrentTenantContext(new HttpContextAccessor { HttpContext = context });
        Assert.Equal("user-1", tenant.UserId);
        Assert.Equal(tenantId, tenant.TenantId);
        Assert.False(tenant.IsPlatformAdmin);
    }

    [Fact]
    public void SuperAdmin_claim_does_not_grant_a_tenant_id()
    {
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, DairyRoles.SuperAdmin)], "test"))
        };
        var tenant = new CurrentTenantContext(new HttpContextAccessor { HttpContext = context });
        Assert.True(tenant.IsPlatformAdmin);
        Assert.Null(tenant.TenantId);
    }

    [Fact]
    public void Initial_roles_include_the_chilling_centre_operator()
    {
        Assert.Equal(["SuperAdmin", "Owner", "Manager", "Collector", "ChillingCentreOperator", "Worker", "Supervisor", "Veterinarian"], DairyRoles.All);
    }

    [Fact]
    public async Task Successful_login_uses_identity_password_hashing()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var user = await fixture.CreateUserAsync("login-success@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        var result = await fixture.SignIn.CheckPasswordSignInAsync(user, IdentityFixture.Password, lockoutOnFailure: true);
        Assert.True(result.Succeeded);
        Assert.NotNull(user.PasswordHash);
        Assert.NotEqual(IdentityFixture.Password, user.PasswordHash);
    }

    [Fact]
    public async Task Tenantless_superadmin_can_be_loaded_by_email_and_sign_in()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var user = await fixture.CreateUserAsync("platform-login@example.test", DairyRoles.SuperAdmin, null);
        Assert.Null(user.TenantId);
        Assert.Equal(Guid.Empty, user.TenantMembershipKey);

        var loaded = await fixture.Users.FindByEmailAsync(user.Email!);
        Assert.NotNull(loaded);
        Assert.Null(loaded.TenantId);
        Assert.Equal(Guid.Empty, loaded.TenantMembershipKey);
        var result = await fixture.SignIn.CheckPasswordSignInAsync(loaded, IdentityFixture.Password, lockoutOnFailure: true);
        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task Invalid_password_is_rejected()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var user = await fixture.CreateUserAsync("login-invalid@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        var result = await fixture.SignIn.CheckPasswordSignInAsync(user, "Wrong!Passw0rd-55", lockoutOnFailure: true);
        Assert.False(result.Succeeded);
        Assert.False(result.IsLockedOut);
    }

    [Fact]
    public async Task Repeated_invalid_passwords_lock_the_account()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var user = await fixture.CreateUserAsync("login-lockout@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        for (var i = 0; i < 5; i++) await fixture.SignIn.CheckPasswordSignInAsync(user, "Wrong!Passw0rd-55", lockoutOnFailure: true);
        var locked = await fixture.SignIn.CheckPasswordSignInAsync(user, IdentityFixture.Password, lockoutOnFailure: true);
        Assert.True(locked.IsLockedOut);
    }

    [Fact]
    public async Task User_creation_assigns_role_and_tenant()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var created = await fixture.UserService.CreateAsync(new CreateUserRequest("Ravi Kumar", "ravi@example.test", "9876543210", IdentityFixture.Password, null, DairyRoles.Collector), TestContext.Current.CancellationToken);
        Assert.Equal(fixture.Tenant.Id, created.TenantId);
        Assert.Contains(DairyRoles.Collector, created.Roles);
        var persisted = await fixture.Users.FindByIdAsync(created.Id);
        Assert.NotNull(persisted?.PasswordHash);
        Assert.NotEqual(IdentityFixture.Password, persisted!.PasswordHash);
    }

    [Fact]
    public async Task User_update_reuses_the_tracked_instance_and_replaces_role()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var user = await fixture.CreateUserAsync("tracked-update@example.test", DairyRoles.Collector, fixture.Tenant.Id);

        var updated = await fixture.UserService.UpdateAsync(user.Id,
            new UpdateUserRequest("Updated Name", "9876543210", DairyRoles.Manager), null, TestContext.Current.CancellationToken);

        Assert.NotNull(updated);
        Assert.Equal("Updated Name", updated.FullName);
        Assert.Contains(DairyRoles.Manager, updated.Roles);
        Assert.DoesNotContain(DairyRoles.Collector, updated.Roles);
    }

    [Fact]
    public async Task User_role_can_be_assigned_and_removed_without_removing_the_last_role()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var user = await fixture.CreateUserAsync("roles@example.test", DairyRoles.Collector, fixture.Tenant.Id);

        Assert.True(await fixture.UserService.AssignRoleAsync(user.Id, DairyRoles.Manager, null, TestContext.Current.CancellationToken));
        Assert.True(await fixture.UserService.RemoveRoleAsync(user.Id, DairyRoles.Collector, null, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<IdentityOperationException>(() => fixture.UserService.RemoveRoleAsync(user.Id, DairyRoles.Manager, null, TestContext.Current.CancellationToken));

        var roles = await fixture.Users.GetRolesAsync(user);
        Assert.Equal([DairyRoles.Manager], roles);
    }

    [Fact]
    public async Task Owner_cannot_demote_themselves_but_can_update_their_profile()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var owner = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(owner);

        await Assert.ThrowsAsync<IdentityOperationException>(() => fixture.UserService.UpdateAsync(owner.Id,
            new UpdateUserRequest("Test Owner", null, DairyRoles.Manager), null, TestContext.Current.CancellationToken));
        var updated = await fixture.UserService.UpdateAsync(owner.Id,
            new UpdateUserRequest("Updated Owner", null, DairyRoles.Owner), null, TestContext.Current.CancellationToken);

        Assert.Equal("Updated Owner", updated?.FullName);
        Assert.Contains(DairyRoles.Owner, updated!.Roles);
    }

    [Fact]
    public async Task Valid_password_reset_token_changes_the_password()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var user = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(user);
        var token = await fixture.Users.GeneratePasswordResetTokenAsync(user);

        var result = await fixture.Users.ResetPasswordAsync(user, token, "Reset!Password2026");

        Assert.True(result.Succeeded);
        Assert.False(await fixture.Users.CheckPasswordAsync(user, IdentityFixture.Password));
        Assert.True(await fixture.Users.CheckPasswordAsync(user, "Reset!Password2026"));
    }

    [Fact]
    public async Task User_search_applies_search_and_pagination()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        await fixture.CreateUserAsync("page-a@example.test", DairyRoles.Collector, fixture.Tenant.Id);
        await fixture.CreateUserAsync("page-b@example.test", DairyRoles.Collector, fixture.Tenant.Id);

        var page = await fixture.UserService.SearchAsync("Test User", null, 2, 1, TestContext.Current.CancellationToken);

        Assert.Equal(2, page.TotalCount);
        Assert.Equal(2, page.Page);
        Assert.Single(page.Items);
    }

    [Fact]
    public async Task Password_change_revokes_all_refresh_sessions()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var user = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(user);
        var refresh = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = JwtTokenService.Hash("refresh-token-to-revoke"),
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(1)
        };
        fixture.Db.RefreshTokens.Add(refresh);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = "test-key-not-for-production-0123456789-abcdef"
        }).Build();
        var controller = new AuthController(fixture.Users, fixture.SignIn, fixture.Db,
            new JwtTokenService(settings, fixture.Users, fixture.Db), new NoopPasswordResetEmailSender(),
            settings, NullLogger<AuthController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id)], "test"))
                }
            }
        };

        var response = await controller.ChangePassword(new ChangePasswordRequest(IdentityFixture.Password, "Changed!Password2026"));

        Assert.IsType<NoContentResult>(response);
        var stored = await fixture.Db.RefreshTokens.AsNoTracking().SingleAsync(x => x.Id == refresh.Id, TestContext.Current.CancellationToken);
        Assert.NotNull(stored.RevokedAt);
        Assert.True(await fixture.Users.CheckPasswordAsync(user, "Changed!Password2026"));
    }

    [Fact]
    public async Task Refresh_token_rotation_is_single_use_and_links_replacement()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var user = await fixture.Users.FindByEmailAsync("owner@example.test");
        Assert.NotNull(user);
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = "test-key-not-for-production-0123456789-abcdef"
        }).Build();
        var tokens = new JwtTokenService(settings, fixture.Users, fixture.Db);
        var original = await tokens.IssueAsync(user, TestContext.Current.CancellationToken);
        var controller = new AuthController(fixture.Users, fixture.SignIn, fixture.Db, tokens,
            new NoopPasswordResetEmailSender(), settings, NullLogger<AuthController>.Instance);

        var rotated = await controller.Refresh(new RefreshRequest(original.RefreshToken), TestContext.Current.CancellationToken);
        var rotatedResponse = Assert.IsType<OkObjectResult>(rotated.Result);
        var newToken = Assert.IsType<TokenResponse>(rotatedResponse.Value);
        Assert.NotEqual(original.RefreshToken, newToken.RefreshToken);
        var oldRecord = await fixture.Db.RefreshTokens.AsNoTracking().SingleAsync(
            x => x.TokenHash == JwtTokenService.Hash(original.RefreshToken), TestContext.Current.CancellationToken);
        Assert.NotNull(oldRecord.RevokedAt);
        Assert.NotNull(oldRecord.ReplacedByTokenId);

        var reuse = await controller.Refresh(new RefreshRequest(original.RefreshToken), TestContext.Current.CancellationToken);
        Assert.IsType<UnauthorizedObjectResult>(reuse.Result);
    }

    [Fact]
    public async Task Tenant_update_persists_changes_and_rejects_duplicate_codes()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var controller = new TenantsController(fixture.Db);

        var response = await controller.Update(fixture.Tenant.Id,
            new TenantUpdateRequest("Updated Dairy", "TEST-02", "Updated Owner", "9000000011", null, null, null, null, null), TestContext.Current.CancellationToken);

        var ok = Assert.IsType<OkObjectResult>(response.Result);
        var updated = Assert.IsType<TenantListItem>(ok.Value);
        Assert.Equal("TEST-02", updated.TenantCode);
        Assert.Equal("Updated Dairy", updated.DairyName);

        var duplicate = new Tenant { DairyName = "Other Dairy", TenantCode = "OTHER-01", OwnerName = "Other Owner", MobileNumber = "9000000012" };
        fixture.Db.Tenants.Add(duplicate);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var conflict = await controller.Update(fixture.Tenant.Id,
            new TenantUpdateRequest("Updated Dairy", "OTHER-01", "Updated Owner", "9000000011", null, null, null, null, null), TestContext.Current.CancellationToken);
        Assert.IsType<ConflictObjectResult>(conflict.Result);
    }

    [Fact]
    public async Task User_deactivation_blocks_future_password_sign_in()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var user = await fixture.CreateUserAsync("inactive@example.test", DairyRoles.Collector, fixture.Tenant.Id);
        Assert.True(await fixture.UserService.SetActiveAsync(user.Id, false, null, TestContext.Current.CancellationToken));
        user = (await fixture.Users.FindByIdAsync(user.Id))!;
        Assert.False(user.IsActive);
        Assert.True(await fixture.Users.IsLockedOutAsync(user));
    }

    [Fact]
    public async Task Tenant_user_cannot_read_or_create_users_for_another_tenant()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var tenantB = new Tenant { DairyName = "Other Dairy", TenantCode = "OTHER-01", OwnerName = "Owner B", MobileNumber = "9000000002" };
        fixture.Db.Tenants.Add(tenantB);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var userB = await fixture.CreateUserAsync("other@example.test", DairyRoles.Collector, tenantB.Id);
        Assert.Null(await fixture.UserService.GetAsync(userB.Id, null, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => fixture.UserService.CreateAsync(new CreateUserRequest("Cross Tenant", "cross@example.test", null, IdentityFixture.Password, tenantB.Id, DairyRoles.Collector), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Jwt_token_contains_role_and_tenant_claims_and_validates()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var user = await fixture.CreateUserAsync("api@example.test", DairyRoles.Manager, fixture.Tenant.Id);
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "DairyManagement.Tests", ["Jwt:Audience"] = "DairyManagement.Tests.Clients",
            ["Jwt:SigningKey"] = "test-key-not-for-production-0123456789-abcdef"
        }).Build();
        var tokens = new JwtTokenService(settings, fixture.Users, fixture.Db);
        var response = await tokens.IssueAsync(user, TestContext.Current.CancellationToken);
        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true, ValidIssuer = "DairyManagement.Tests", ValidateAudience = true,
            ValidAudience = "DairyManagement.Tests.Clients", ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings["Jwt:SigningKey"]!)),
            ValidateLifetime = true, RoleClaimType = ClaimTypes.Role
        };
        var principal = new JwtSecurityTokenHandler().ValidateToken(response.AccessToken, parameters, out _);
        Assert.True(principal.IsInRole(DairyRoles.Manager));
        Assert.Equal(fixture.Tenant.Id.ToString(), principal.FindFirst("tenantid")?.Value);
        Assert.NotEqual(response.RefreshToken, JwtTokenService.Hash(response.RefreshToken));
    }
}

internal sealed class NoopPasswordResetEmailSender : IPasswordResetEmailSender
{
    public Task SendAsync(string email, string resetLink, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

internal sealed class IdentityFixture : IAsyncDisposable
{
    public const string Password = "Strong!Passw0rd-123";
    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _provider;
    private readonly TestTenantContext _tenantContext;
    public ApplicationDbContext Db { get; }
    public DbContextOptions<ApplicationDbContext> DbOptions => _provider.GetRequiredService<DbContextOptions<ApplicationDbContext>>();
    public UserManager<ApplicationUser> Users { get; }
    public RoleManager<ApplicationRole> Roles { get; }
    public SignInManager<ApplicationUser> SignIn { get; }
    public IUserManagementService UserService { get; }
    public Tenant Tenant { get; }
    public TestTenantContext TenantContext => _tenantContext;
    public IFarmerPortalTenantWriteScope PortalWriteScope => _provider.GetRequiredService<IFarmerPortalTenantWriteScope>();

    private IdentityFixture(SqliteConnection connection, ServiceProvider provider, TestTenantContext tenantContext, ApplicationDbContext db, UserManager<ApplicationUser> users, RoleManager<ApplicationRole> roles, SignInManager<ApplicationUser> signIn, IUserManagementService userService, Tenant tenant)
    { _connection = connection; _provider = provider; _tenantContext = tenantContext; Db = db; Users = users; Roles = roles; SignIn = signIn; UserService = userService; Tenant = tenant; }

    public static async Task<IdentityFixture> CreateAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var context = new TestTenantContext();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddCookie(IdentityConstants.ApplicationScheme);
        services.AddScoped<IFarmerPortalTenantWriteScope, FarmerPortalTenantWriteScope>();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.Stores.SchemaVersion = IdentitySchemaVersions.Version2;
            options.Password.RequiredLength = 12; options.Password.RequireDigit = true;
            options.Password.RequireUppercase = true; options.Password.RequireLowercase = true;
            options.Password.RequireNonAlphanumeric = true; options.User.RequireUniqueEmail = true;
            options.Lockout.AllowedForNewUsers = true; options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        }).AddRoles<ApplicationRole>().AddEntityFrameworkStores<ApplicationDbContext>().AddSignInManager().AddDefaultTokenProviders();
        services.AddSingleton<ITenantContext>(context);
        services.AddScoped<IUserManagementService, UserManagementService>();
        services.AddScoped<IRoleSeeder, RoleSeeder>();
        var provider = services.BuildServiceProvider();
        var db = provider.GetRequiredService<ApplicationDbContext>();
        await db.Database.EnsureCreatedAsync();
        var seeder = provider.GetRequiredService<IRoleSeeder>();
        await seeder.SeedAsync();
        var roles = provider.GetRequiredService<RoleManager<ApplicationRole>>();
        var users = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var tenant = new Tenant { DairyName = "Test Dairy", TenantCode = "TEST-01", OwnerName = "Test Owner", MobileNumber = "9000000001" };
        db.Tenants.Add(tenant); await db.SaveChangesAsync();
        var owner = new ApplicationUser { UserName = "owner@example.test", Email = "owner@example.test", EmailConfirmed = true, FullName = "Test Owner", TenantId = tenant.Id, IsActive = true };
        var createOwner = await users.CreateAsync(owner, Password);
        if (!createOwner.Succeeded) throw new InvalidOperationException(string.Join(";", createOwner.Errors.Select(x => x.Code)));
        await users.AddToRoleAsync(owner, DairyRoles.Owner);
        context.UserId = owner.Id; context.TenantId = tenant.Id; context.IsOwner = true;
        return new IdentityFixture(connection, provider, context, db, users, roles, provider.GetRequiredService<SignInManager<ApplicationUser>>(), provider.GetRequiredService<IUserManagementService>(), tenant);
    }

    public async Task<ApplicationUser> CreateUserAsync(string email, string role, Guid? tenantId)
    {
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, FullName = "Test User", TenantId = tenantId, IsActive = true };
        var result = await Users.CreateAsync(user, Password);
        if (!result.Succeeded) throw new InvalidOperationException(string.Join(";", result.Errors.Select(x => x.Code)));
        await Users.AddToRoleAsync(user, role);
        return user;
    }

    public async ValueTask DisposeAsync()
    {
        await _provider.DisposeAsync();
        await _connection.DisposeAsync();
    }
}

internal sealed class TestTenantContext : ITenantContext
{
    public string? UserId { get; set; }
    public Guid? TenantId { get; set; }
    public bool IsPlatformAdmin { get; set; }
    public bool IsCollector { get; set; }
    public bool IsOwner { get; set; }
    public bool IsManager { get; set; }
    public bool IsVeterinarian { get; set; }
    public bool IsChillingCentreOperator { get; set; }
    public bool IsWorker { get; set; }
    public bool IsSupervisor { get; set; }
}



