using System.Data;
using System.Globalization;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace DairyManagement.Data.Operations;

internal sealed class TenantCodeGenerator(ApplicationDbContext db)
{
    public async Task<string> NextAsync(Guid tenantId, string codeType, string prefix, CancellationToken cancellationToken)
    {
        IDbContextTransaction? ownedTransaction = null;
        if (db.Database.CurrentTransaction is null)
            ownedTransaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        try
        {
            TenantCodeCounter? counter;
            if (db.Database.IsSqlServer())
            {
                counter = await db.TenantCodeCounters
                    .FromSqlInterpolated($"SELECT * FROM [TenantCodeCounters] WITH (UPDLOCK, HOLDLOCK) WHERE [TenantId] = {tenantId} AND [CodeType] = {codeType}")
                    .SingleOrDefaultAsync(cancellationToken);
            }
            else
            {
                counter = await db.TenantCodeCounters.SingleOrDefaultAsync(
                    item => item.TenantId == tenantId && item.CodeType == codeType,
                    cancellationToken);
            }

            if (counter is null)
            {
                counter = new TenantCodeCounter { TenantId = tenantId, CodeType = codeType, LastValue = 1 };
                db.TenantCodeCounters.Add(counter);
            }
            else
            {
                counter.LastValue = checked(counter.LastValue + 1);
            }

            await db.SaveChangesAsync(cancellationToken);
            if (ownedTransaction is not null) await ownedTransaction.CommitAsync(cancellationToken);
            return prefix + counter.LastValue.ToString("D6", CultureInfo.InvariantCulture);
        }
        catch
        {
            if (ownedTransaction is not null) await ownedTransaction.RollbackAsync(CancellationToken.None);
            throw;
        }
        finally
        {
            if (ownedTransaction is not null) await ownedTransaction.DisposeAsync();
        }
    }
}
