using System.Data;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DairyManagement.Data.Operations;

public sealed partial class ExpenseManagementService
{
    public async Task<IReadOnlyList<RecurringExpenseScheduleDetails>> GetRecurringSchedulesAsync(CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesView, ct);
        var query = Db.RecurringExpenseSchedules.AsNoTracking().Where(x => x.TenantId == tenant);
        if (TenantContext.IsManager && !TenantContext.IsOwner)
        {
            var assigned = await AssignedManagerCentresAsync(tenant, ct);
            query = query.Where(x => !x.CentreId.HasValue || assigned.Contains(x.CentreId.Value));
        }
        var schedules = await query.OrderBy(x => x.NextOccurrenceDate).ToListAsync(ct);
        return await MapSchedulesAsync(tenant, schedules, ct);
    }

    public async Task<RecurringExpenseScheduleDetails> CreateRecurringScheduleAsync(CreateRecurringExpenseRequest request, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesCreate, ct); var actor = RequireUserId();
        if (!Enum.IsDefined(request.Frequency) || request.Interval is < 1 or > 12) throw new OperationalOperationException("Choose a supported schedule frequency and interval.");
        ValidateMoney(request.AmountBeforeTaxEstimate, "Estimated amount"); ValidateMoney(request.TaxAmountEstimate, "Estimated tax", true);
        if (request.EndsOn < request.StartsOn) throw new OperationalOperationException("Schedule end date must be on or after the start date.");
        if (request.Frequency == ExpenseScheduleFrequency.Monthly && request.DayOfMonth is null) throw new OperationalOperationException("Choose a day of month for a monthly schedule.");
        if (request.Frequency != ExpenseScheduleFrequency.Monthly && request.DayOfMonth.HasValue) throw new OperationalOperationException("Day of month applies only to monthly schedules.");
        if (request.DayOfMonth is < 1 or > 31) throw new OperationalOperationException("Day of month must be from 1 to 31.");
        var category = await Db.ExpenseCategories.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == request.CategoryId && x.IsActive, ct)
            ?? throw new OperationalOperationException("Choose an active category from this dairy.");
        _ = category;
        if (request.VendorId.HasValue && !await Db.InventorySuppliers.AnyAsync(x => x.TenantId == tenant && x.Id == request.VendorId && x.IsActive, ct)) throw new OperationalOperationException("Choose an active vendor from this dairy.");
        if (request.CentreId.HasValue && !await Db.ChillingCentres.AnyAsync(x => x.TenantId == tenant && x.Id == request.CentreId, ct)) throw new OperationalOperationException("Centre not found.");
        if (request.RouteId.HasValue && !await Db.CollectionRoutes.AnyAsync(x => x.TenantId == tenant && x.Id == request.RouteId, ct)) throw new OperationalOperationException("Route not found.");
        if (request.VehicleId.HasValue && !await Db.ExpenseVehicles.AnyAsync(x => x.TenantId == tenant && x.Id == request.VehicleId, ct)) throw new OperationalOperationException("Vehicle not found.");
        await EnsureExpenseCentreAccessAsync(tenant, request.CentreId, ct);
        var row = new RecurringExpenseSchedule { TenantId = tenant, Name = CleanRequired(request.Name, "Schedule name", 100, 2),
            Frequency = request.Frequency, Interval = request.Interval, StartsOn = request.StartsOn,
            EndsOn = request.EndsOn, NextOccurrenceDate = request.StartsOn, CategoryId = request.CategoryId, VendorId = request.VendorId,
            DayOfMonth = request.DayOfMonth ?? request.StartsOn.Day,
            AmountBeforeTaxEstimate = request.AmountBeforeTaxEstimate, TaxAmountEstimate = request.TaxAmountEstimate,
            Description = CleanOptional(request.Description), CentreId = request.CentreId, RouteId = request.RouteId,
            VehicleId = request.VehicleId, CreatedBy = actor };
        Touch(row); Db.RecurringExpenseSchedules.Add(row); AddAudit(tenant, "RecurringExpenseSchedule", row.Id, "Created", actor,
            $"{row.Name}; {row.Frequency} every {row.Interval}; starts {row.StartsOn}."); await Db.SaveChangesAsync(ct);
        return (await MapSchedulesAsync(tenant, [row], ct))[0];
    }

    public async Task<RecurringExpenseScheduleDetails> SetRecurringSchedulePausedAsync(Guid id, bool paused, string expectedRowVersion, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesCreate, ct); var actor = RequireUserId();
        var row = await Db.RecurringExpenseSchedules.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct)
            ?? throw new OperationalOperationException("Recurring schedule not found.");
        CheckVersion(row.RowVersion, expectedRowVersion);
        if (row.IsPaused != paused) { row.IsPaused = paused; Touch(row); AddAudit(tenant, "RecurringExpenseSchedule", row.Id, paused ? "Paused" : "Resumed", actor); await Db.SaveChangesAsync(ct); }
        return (await MapSchedulesAsync(tenant, [row], ct))[0];
    }

    public async Task<int> GenerateDueRecurringDraftsAsync(CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesCreate, ct);
        return await new RecurringExpenseDraftGenerationService(Db).GenerateForTenantAsync(tenant, RequireUserId(), ct);
    }

    private async Task<IReadOnlyList<RecurringExpenseScheduleDetails>> MapSchedulesAsync(Guid tenant, IReadOnlyList<RecurringExpenseSchedule> rows, CancellationToken ct)
    {
        var categoryIds = rows.Select(x => x.CategoryId).Distinct().ToArray(); var vendorIds = rows.Where(x => x.VendorId.HasValue).Select(x => x.VendorId!.Value).Distinct().ToArray();
        var categories = categoryIds.Length == 0 ? new Dictionary<Guid, string>() : await Db.ExpenseCategories.AsNoTracking().Where(x => x.TenantId == tenant && categoryIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var vendors = vendorIds.Length == 0 ? new Dictionary<Guid, string>() : await Db.InventorySuppliers.AsNoTracking().Where(x => x.TenantId == tenant && vendorIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        return rows.Select(x => new RecurringExpenseScheduleDetails(x.Id, x.Name, x.Frequency, x.Interval, x.DayOfMonth, x.StartsOn,
            x.EndsOn, x.NextOccurrenceDate, x.CategoryId, categories.GetValueOrDefault(x.CategoryId) ?? "", x.VendorId,
            x.VendorId.HasValue ? vendors.GetValueOrDefault(x.VendorId.Value) : null, x.AmountBeforeTaxEstimate,
            x.TaxAmountEstimate, x.IsPaused, Version(x.RowVersion))).ToArray();
    }
}

/// <summary>Scheduler-only path. Each invocation carries an explicit tenant ID and uses uniqueness plus a serializable lock for retries.</summary>
internal sealed class RecurringExpenseDraftGenerationService(ApplicationDbContext db)
{
    public async Task<int> GenerateForTenantAsync(Guid tenantId, string actor, CancellationToken ct)
    {
        var settings = await db.TenantExpenseSettings.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId, ct);
        var zoneId = settings?.TimeZoneId ?? "Asia/Kolkata";
        TimeZoneInfo zone; try { zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId); } catch { zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"); }
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        var dueIds = await db.RecurringExpenseSchedules.AsNoTracking().Where(x => x.TenantId == tenantId && !x.IsPaused && x.NextOccurrenceDate <= today)
            .OrderBy(x => x.NextOccurrenceDate).Select(x => x.Id).Take(100).ToArrayAsync(ct);
        var created = 0;
        foreach (var id in dueIds)
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            RecurringExpenseSchedule? schedule;
            if (db.Database.IsSqlServer())
                schedule = await db.RecurringExpenseSchedules.FromSqlInterpolated($"SELECT * FROM [RecurringExpenseSchedules] WITH (UPDLOCK, HOLDLOCK) WHERE [TenantId] = {tenantId} AND [Id] = {id}").SingleOrDefaultAsync(ct);
            else schedule = await db.RecurringExpenseSchedules.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
            if (schedule is null || schedule.IsPaused) { await tx.CommitAsync(ct); continue; }
            var iterationLimit = 120;
            while (schedule.NextOccurrenceDate <= today && (!schedule.EndsOn.HasValue || schedule.NextOccurrenceDate <= schedule.EndsOn.Value) && iterationLimit-- > 0)
            {
                var occurrence = schedule.NextOccurrenceDate;
                var already = await db.RecurringExpenseOccurrences.AnyAsync(x => x.TenantId == tenantId && x.ScheduleId == schedule.Id && x.OccurrenceDate == occurrence, ct);
                if (!already)
                {
                    var key = DeterministicKey(tenantId, schedule.Id, occurrence);
                    var expense = await db.DairyExpenses.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == key, ct);
                    if (expense is null)
                    {
                        var code = await new TenantCodeGenerator(db).NextAsync(tenantId, "DairyExpense", "EXP-", ct);
                        var gross = schedule.AmountBeforeTaxEstimate + schedule.TaxAmountEstimate;
                        expense = new DairyExpense { TenantId = tenantId, ExpenseNumber = code, ExpenseDate = occurrence, CategoryId = schedule.CategoryId,
                            VendorId = schedule.VendorId, Description = schedule.Description, AmountBeforeTax = schedule.AmountBeforeTaxEstimate,
                            TaxAmount = schedule.TaxAmountEstimate, TotalAmount = gross, IdempotencyKey = key, Status = DairyExpenseStatus.Draft,
                            SourceType = "Recurring", RecurringScheduleId = schedule.Id, RecurringOccurrenceDate = occurrence, CreatedBy = actor };
                        db.DairyExpenses.Add(expense);
                        db.ExpenseAllocations.Add(new ExpenseAllocation { TenantId = tenantId, ExpenseId = expense.Id, CentreId = schedule.CentreId,
                            RouteId = schedule.RouteId, VehicleId = schedule.VehicleId, AllocatedAmount = gross });
                        db.OperationalAuditLogs.Add(new OperationalAuditLog { TenantId = tenantId, EntityType = "DairyExpense", EntityId = expense.Id,
                            ActionName = "RecurringDraftGenerated", PerformedBy = actor, Timestamp = DateTimeOffset.UtcNow, Details = $"schedule={schedule.Id}; occurrence={occurrence}." });
                    }
                    db.RecurringExpenseOccurrences.Add(new RecurringExpenseOccurrence { TenantId = tenantId, ScheduleId = schedule.Id, OccurrenceDate = occurrence, ExpenseId = expense.Id });
                    created++;
                }
                schedule.NextOccurrenceDate = NextDate(schedule, occurrence); 
                if (schedule.EndsOn.HasValue && schedule.NextOccurrenceDate > schedule.EndsOn.Value) schedule.IsPaused = true;
                await db.SaveChangesAsync(ct);
            }
            await tx.CommitAsync(ct);
        }
        return created;
    }

    internal static DateOnly NextDate(RecurringExpenseSchedule schedule, DateOnly current)
    {
        return schedule.Frequency switch
        {
            ExpenseScheduleFrequency.Weekly => current.AddDays(7 * schedule.Interval),
            ExpenseScheduleFrequency.Monthly => MonthOccurrence(current, schedule.Interval, schedule.DayOfMonth ?? current.Day),
            ExpenseScheduleFrequency.Quarterly => MonthOccurrence(current, 3 * schedule.Interval, schedule.DayOfMonth ?? current.Day),
            ExpenseScheduleFrequency.Annual => MonthOccurrence(current, 12 * schedule.Interval, schedule.DayOfMonth ?? current.Day),
            _ => throw new InvalidOperationException("Unsupported recurring frequency.")
        };
    }
    private static DateOnly MonthOccurrence(DateOnly current, int months, int day)
    {
        var month = new DateOnly(current.Year, current.Month, 1).AddMonths(months);
        return new DateOnly(month.Year, month.Month, Math.Min(day, DateTime.DaysInMonth(month.Year, month.Month)));
    }
    private static Guid DeterministicKey(Guid tenant, Guid schedule, DateOnly date)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"{tenant:N}|{schedule:N}|{date:yyyy-MM-dd}"));
        return new Guid(bytes.AsSpan(0, 16));
    }
}

internal sealed class RecurringExpenseDraftWorker(IServiceScopeFactory scopes, ILogger<RecurringExpenseDraftWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var tenants = await db.Tenants.AsNoTracking().Where(x => x.IsActive).Select(x => x.Id).ToArrayAsync(stoppingToken);
                var generator = new RecurringExpenseDraftGenerationService(db);
                foreach (var tenant in tenants)
                    try { await generator.GenerateForTenantAsync(tenant, "System:RecurringExpenseScheduler", stoppingToken); }
                    catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogError(ex, "Expense recurring draft generation failed for tenant {TenantId}.", tenant); }
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogError(ex, "Expense recurring scheduler iteration failed."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
