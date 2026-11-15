using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

var options = new DbContextOptionsBuilder<ApplicationDbContext>()
    .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=DairyManagement;Trusted_Connection=True;TrustServerCertificate=True")
    .Options;
await using var db = new ApplicationDbContext(options);
if (args.Length > 0 && args[0] == "--verify-snapshot")
{
    var snapshot = db.GetService<IMigrationsAssembly>().ModelSnapshot
        ?? throw new InvalidOperationException("Migration snapshot is not registered.");
    var differ = db.GetService<IMigrationsModelDiffer>();
    var initializer = db.GetService<IModelRuntimeInitializer>();
    var snapshotModel = initializer.Initialize(snapshot.Model, designTime: true);
    var currentModel = db.GetService<IDesignTimeModel>().Model;
    var differences = differ.GetDifferences(snapshotModel.GetRelationalModel(), currentModel.GetRelationalModel());
    Console.WriteLine($"Snapshot/model difference operations: {differences.Count}");
    foreach (var difference in differences)
        Console.WriteLine(difference is Microsoft.EntityFrameworkCore.Migrations.Operations.AlterColumnOperation column
            ? $"{column.GetType().Name}: {column.Table}.{column.Name} ({column.ClrType.Name})"
            : difference.GetType().Name);
    return;
}
if (args.Length != 1) throw new ArgumentException("Pass the output .sql file path.");
await File.WriteAllTextAsync(args[0], db.Database.GenerateCreateScript());
Console.WriteLine($"Generated SQL schema at {Path.GetFullPath(args[0])}");
