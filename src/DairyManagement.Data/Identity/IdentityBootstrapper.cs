using DairyManagement.Core.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;

namespace DairyManagement.Data.Identity;

public interface IIdentityBootstrapper
{
    Task CreateInitialSuperAdminAsync(CancellationToken cancellationToken = default);
}

public sealed class IdentityBootstrapper(IConfiguration configuration, UserManager<ApplicationUser> users, RoleManager<ApplicationRole> roles) : IIdentityBootstrapper
{
    public async Task CreateInitialSuperAdminAsync(CancellationToken cancellationToken = default)
    {
        if (!await roles.RoleExistsAsync(DairyRoles.SuperAdmin))
            throw new InvalidOperationException("Seed Identity roles before bootstrapping the platform administrator.");
        if ((await users.GetUsersInRoleAsync(DairyRoles.SuperAdmin)).Count > 0)
            throw new InvalidOperationException("A SuperAdmin already exists; bootstrap is one-time only.");
        var email = configuration["Bootstrap:Email"]?.Trim();
        var fullName = configuration["Bootstrap:FullName"]?.Trim();
        var password = configuration["Bootstrap:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Set Bootstrap:Email, Bootstrap:FullName and Bootstrap:Password using user-secrets or deployment secrets.");
        if (await users.FindByEmailAsync(email) is not null)
            throw new InvalidOperationException("The bootstrap email is already registered. Use an unused platform administrator email.");
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, FullName = fullName, IsActive = true, TenantId = null, CreatedAt = DateTimeOffset.UtcNow };
        var create = await users.CreateAsync(user, password);
        if (!create.Succeeded) throw new InvalidOperationException($"SuperAdmin bootstrap failed: {string.Join(", ", create.Errors.Select(x => x.Code))}");
        var assign = await users.AddToRoleAsync(user, DairyRoles.SuperAdmin);
        if (!assign.Succeeded)
        {
            await users.DeleteAsync(user);
            throw new InvalidOperationException($"SuperAdmin role assignment failed: {string.Join(", ", assign.Errors.Select(x => x.Code))}");
        }
    }
}
