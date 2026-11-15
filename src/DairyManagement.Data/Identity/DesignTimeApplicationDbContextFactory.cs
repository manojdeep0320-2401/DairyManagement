using DairyManagement.Core.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DairyManagement.Data.Identity;

/// <summary>Allows EF migrations to be created from the Data project without starting the Web host.</summary>
public sealed class DesignTimeApplicationDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("DAIRY_MIGRATION_CONNECTION")
            ?? "Data Source=(localdb)\\MSSQLLocalDB;Initial Catalog=DairyManagement;Integrated Security=True;Encrypt=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(connection, sql => sql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.GetName().Name))
            .Options;
        return new ApplicationDbContext(options, tenantContext: null);
    }
}
