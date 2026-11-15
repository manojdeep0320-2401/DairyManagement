using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed partial class ExpenseManagementService : TenantOperationsServiceBase, IExpenseManagementService
{
    private readonly ITenantMilkCollectionPermissionService _permissions;
    private readonly IExpenseDocumentStorage _documents;
    private readonly IExpenseMalwareScanner _scanner;
    private const decimal MaxMoney = 9_999_999_999_999_999.99m;
    private static readonly (string Code, string Name)[] DefaultCategories =
    [
        ("FUEL", "Fuel and Diesel"), ("ELECTRICITY", "Electricity"), ("TRANSPORT", "Transport"),
        ("VEHICLE_MAINT", "Vehicle Maintenance"), ("EQUIP_MAINT", "Equipment Maintenance"),
        ("CHILLING", "Chilling Centre Operations"), ("TEMP_LABOUR", "Temporary Labour"),
        ("RENT", "Rent"), ("WATER", "Water"), ("CLEANING", "Cleaning and Sanitation"),
        ("PACKAGING", "Packaging"), ("OFFICE", "Office Expenses"), ("COMMUNICATION", "Communication"),
        ("PROFESSIONAL", "Professional Fees"), ("OTHER", "Other")
    ];

    public ExpenseManagementService(ApplicationDbContext db, ITenantContext tenantContext,
        ITenantMilkCollectionPermissionService permissions, IExpenseDocumentStorage documents,
        IExpenseMalwareScanner scanner, ISecurityComplianceService? securityCompliance = null)
        : base(db, tenantContext, securityCompliance)
    {
        _permissions = permissions; _documents = documents; _scanner = scanner;
    }

    private async Task<Guid> RequireExpensePermissionAsync(TenantMilkCollectionPermission permission, CancellationToken ct)
    {
        var tenant = RequireTenantId();
        if (TenantContext.IsOwner) return tenant;
        if (TenantContext.IsManager && await _permissions.HasAsync(permission, ct)) return tenant;
        throw new UnauthorizedAccessException($"Owner access or explicit {permission} permission is required.");
    }

    private async Task<Guid[]> AssignedManagerCentresAsync(Guid tenant, CancellationToken ct)
    {
        if (!TenantContext.IsManager || TenantContext.IsOwner) return [];
        var user = RequireUserId();
        return await Db.ChillingCentreUserAssignments.AsNoTracking().Where(x => x.TenantId == tenant && x.UserId == user
                && x.AssignmentType == ChillingCentreAssignmentType.Manager && x.IsActive)
            .Select(x => x.ChillingCentreId).Distinct().ToArrayAsync(ct);
    }

    private async Task EnsureExpenseCentreAccessAsync(Guid tenant, Guid? centreId, CancellationToken ct)
    {
        if (!centreId.HasValue || TenantContext.IsOwner) return;
        if (!TenantContext.IsManager || !await Db.ChillingCentreUserAssignments.AnyAsync(x => x.TenantId == tenant
                && x.ChillingCentreId == centreId && x.UserId == TenantContext.UserId
                && x.AssignmentType == ChillingCentreAssignmentType.Manager && x.IsActive, ct))
            throw new UnauthorizedAccessException("Managers can access expenses only for centres where they are the assigned centre manager.");
    }

    private async Task EnsureExpenseAccessAsync(Guid tenant, Guid expenseId, CancellationToken ct)
    {
        if (TenantContext.IsOwner) return;
        var centres = await Db.ExpenseAllocations.AsNoTracking().Where(x => x.TenantId == tenant && x.ExpenseId == expenseId && x.CentreId.HasValue)
            .Select(x => x.CentreId).Distinct().ToArrayAsync(ct);
        foreach (var centreId in centres) await EnsureExpenseCentreAccessAsync(tenant, centreId, ct);
    }

    private async Task<IQueryable<DairyExpense>> ScopeExpensesToManagerCentresAsync(Guid tenant, IQueryable<DairyExpense> query, CancellationToken ct)
    {
        if (!TenantContext.IsManager || TenantContext.IsOwner) return query;
        var assigned = await AssignedManagerCentresAsync(tenant, ct);
        return query.Where(e => !Db.ExpenseAllocations.Any(a => a.TenantId == tenant && a.ExpenseId == e.Id
            && a.CentreId.HasValue && !assigned.Contains(a.CentreId.Value)));
    }

    private static string Version(byte[] value) => Convert.ToBase64String(value);
    private static void CheckVersion(byte[] current, string? expected)
    {
        if (string.IsNullOrWhiteSpace(expected)) throw new OperationalOperationException("Refresh the record and submit its current version.");
        byte[] supplied;
        try { supplied = Convert.FromBase64String(expected); }
        catch (FormatException) { throw new OperationalOperationException("The record version is invalid. Refresh and try again."); }
        if (!CryptographicOperations.FixedTimeEquals(current, supplied)) throw new DbUpdateConcurrencyException("This record changed. Refresh the page and review the latest values.");
    }
    private void Touch(object entity)
    {
        if (!Db.Database.IsSqlServer())
        {
            var property = entity.GetType().GetProperty("RowVersion");
            if (property?.PropertyType == typeof(byte[])) property.SetValue(entity, RandomNumberGenerator.GetBytes(8));
        }
    }
    private static string CleanRequired(string? value, string label, int max, int min = 1)
    {
        var cleaned = value?.Trim();
        if (string.IsNullOrWhiteSpace(cleaned) || cleaned.Length < min || cleaned.Length > max)
            throw new OperationalOperationException($"{label} must contain {min} to {max} characters.");
        return cleaned;
    }
    private static void ValidateMoney(decimal amount, string label, bool allowZero = false)
    {
        if (amount < (allowZero ? 0m : 0.01m) || amount > MaxMoney || decimal.Round(amount, 2) != amount)
            throw new OperationalOperationException($"{label} must be {(allowZero ? "non-negative" : "positive")} and use at most two decimal places.");
    }
    private async Task<TenantExpenseSettings> GetOrCreateSettingsAsync(Guid tenant, CancellationToken ct)
    {
        var setting = await Db.TenantExpenseSettings.SingleOrDefaultAsync(x => x.TenantId == tenant, ct);
        if (setting is not null) return setting;
        var timezone = await Db.TenantMilkCollectionSettings.AsNoTracking().Where(x => x.TenantId == tenant)
            .Select(x => x.TimeZoneId).SingleOrDefaultAsync(ct) ?? "Asia/Kolkata";
        setting = new TenantExpenseSettings { TenantId = tenant, UpdatedBy = "System", TimeZoneId = timezone };
        Db.TenantExpenseSettings.Add(setting); Touch(setting);
        try { await Db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { Db.Entry(setting).State = EntityState.Detached; return await Db.TenantExpenseSettings.SingleAsync(x => x.TenantId == tenant, ct); }
        return setting;
    }

    public async Task<TenantExpenseSettingsDetails> GetSettingsAsync(CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesView, ct);
        var row = await GetOrCreateSettingsAsync(tenant, ct);
        return new(row.ManagerApprovalLimit, row.AllowSelfApproval, row.RequirePaymentReference, row.TimeZoneId, Version(row.RowVersion));
    }

    public async Task<TenantExpenseSettingsDetails> UpdateSettingsAsync(UpdateTenantExpenseSettingsRequest request, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesManageBudget, ct);
        var actor = RequireUserId();
        if (request.ManagerApprovalLimit is < 0 or > MaxMoney) throw new OperationalOperationException("Manager approval limit must be non-negative.");
        if (string.IsNullOrWhiteSpace(request.TimeZoneId)) throw new OperationalOperationException("Choose the tenant time zone.");
        try { _ = TimeZoneInfo.FindSystemTimeZoneById(request.TimeZoneId.Trim()); }
        catch (TimeZoneNotFoundException) { throw new OperationalOperationException("The selected time zone is not supported."); }
        catch (InvalidTimeZoneException) { throw new OperationalOperationException("The selected time zone is not supported."); }
        var row = await GetOrCreateSettingsAsync(tenant, ct);
        CheckVersion(row.RowVersion, request.ExpectedRowVersion);
        row.ManagerApprovalLimit = request.ManagerApprovalLimit.HasValue ? decimal.Round(request.ManagerApprovalLimit.Value, 2, MidpointRounding.AwayFromZero) : null;
        row.AllowSelfApproval = request.AllowSelfApproval; row.RequirePaymentReference = request.RequirePaymentReference;
        row.TimeZoneId = request.TimeZoneId.Trim(); row.UpdatedBy = actor; row.UpdatedAtUtc = DateTimeOffset.UtcNow; Touch(row);
        AddAudit(tenant, "TenantExpenseSettings", tenant, "Updated", actor,
            $"managerLimit={row.ManagerApprovalLimit}; selfApproval={row.AllowSelfApproval}; paymentReference={row.RequirePaymentReference}; timezone={row.TimeZoneId}.");
        await Db.SaveChangesAsync(ct);
        return new(row.ManagerApprovalLimit, row.AllowSelfApproval, row.RequirePaymentReference, row.TimeZoneId, Version(row.RowVersion));
    }

    public async Task<IReadOnlyList<ExpenseReceiptPolicyDetails>> GetReceiptPoliciesAsync(CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesView, ct);
        return await Db.ExpenseReceiptPolicies.AsNoTracking().Where(x => x.TenantId == tenant)
            .OrderBy(x => x.CategoryId).ThenBy(x => x.EffectiveFrom)
            .Select(x => new ExpenseReceiptPolicyDetails(x.Id, x.CategoryId, x.AlwaysRequireReceipt,
                x.ReceiptRequiredAtOrAboveAmount, x.EffectiveFrom, x.EffectiveTo, Version(x.RowVersion))).ToListAsync(ct);
    }

    public async Task<ExpenseReceiptPolicyDetails> CreateReceiptPolicyAsync(CreateExpenseReceiptPolicyRequest request, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesManageBudget, ct);
        var actor = RequireUserId();
        if (request.EffectiveTo < request.EffectiveFrom) throw new OperationalOperationException("Receipt policy end date must be on or after its start date.");
        if (!request.AlwaysRequireReceipt && !request.ReceiptRequiredAtOrAboveAmount.HasValue)
            throw new OperationalOperationException("Set a receipt threshold or require receipts for every expense in this policy.");
        if (request.ReceiptRequiredAtOrAboveAmount.HasValue) ValidateMoney(request.ReceiptRequiredAtOrAboveAmount.Value, "Receipt threshold", true);
        if (request.CategoryId.HasValue && !await Db.ExpenseCategories.AnyAsync(x => x.TenantId == tenant && x.Id == request.CategoryId && x.IsActive, ct))
            throw new OperationalOperationException("Choose an active category from this dairy.");
        var end = request.EffectiveTo ?? DateOnly.MaxValue;
        var overlaps = await Db.ExpenseReceiptPolicies.Where(x => x.TenantId == tenant && x.CategoryId == request.CategoryId
            && x.EffectiveFrom <= end && (x.EffectiveTo ?? DateOnly.MaxValue) >= request.EffectiveFrom).ToListAsync(ct);
        foreach (var previous in overlaps)
        {
            if (previous.EffectiveFrom >= request.EffectiveFrom)
                throw new OperationalOperationException("A receipt policy already starts on or after this effective date. Choose a later date or resolve the future policy first.");
            previous.EffectiveTo = request.EffectiveFrom.AddDays(-1); previous.ChangedBy = actor; previous.ChangedAtUtc = DateTimeOffset.UtcNow; Touch(previous);
            AddAudit(tenant, "ExpenseReceiptPolicy", previous.Id, "Superseded", actor, $"Closed at {previous.EffectiveTo} before policy {request.EffectiveFrom}.");
        }
        var row = new ExpenseReceiptPolicy { TenantId = tenant, CategoryId = request.CategoryId,
            AlwaysRequireReceipt = request.AlwaysRequireReceipt, ReceiptRequiredAtOrAboveAmount = request.ReceiptRequiredAtOrAboveAmount,
            EffectiveFrom = request.EffectiveFrom, EffectiveTo = request.EffectiveTo, ChangedBy = actor };
        Touch(row); Db.ExpenseReceiptPolicies.Add(row); AddAudit(tenant, "ExpenseReceiptPolicy", row.Id, "Created", actor, $"Category={row.CategoryId}; effective={row.EffectiveFrom}..{row.EffectiveTo}; always={row.AlwaysRequireReceipt}; threshold={row.ReceiptRequiredAtOrAboveAmount}.");
        await Db.SaveChangesAsync(ct);
        return new(row.Id, row.CategoryId, row.AlwaysRequireReceipt, row.ReceiptRequiredAtOrAboveAmount, row.EffectiveFrom, row.EffectiveTo, Version(row.RowVersion));
    }

    public async Task<IReadOnlyList<ExpenseCategoryDetails>> GetCategoriesAsync(CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesView, ct);
        await EnsureDefaultCategoriesAsync(tenant, ct);
        return await Db.ExpenseCategories.AsNoTracking().Where(x => x.TenantId == tenant)
            .OrderBy(x => x.Name).Select(x => new ExpenseCategoryDetails(x.Id, x.CategoryCode, x.Name, x.ParentCategoryId, x.IsActive, Version(x.RowVersion))).ToListAsync(ct);
    }

    private async Task EnsureDefaultCategoriesAsync(Guid tenant, CancellationToken ct)
    {
        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var existing = await Db.ExpenseCategories.Where(x => x.TenantId == tenant).Select(x => x.CategoryCode).ToListAsync(ct);
        foreach (var (code, name) in DefaultCategories.Where(item => !existing.Contains(item.Code, StringComparer.OrdinalIgnoreCase)))
        {
            var row = new ExpenseCategory { TenantId = tenant, CategoryCode = code, Name = name, CreatedBy = RequireUserId() };
            Touch(row); Db.ExpenseCategories.Add(row);
        }
        if (Db.ChangeTracker.Entries<ExpenseCategory>().Any(x => x.State == EntityState.Added))
        {
            AddAudit(tenant, "ExpenseCategory", Guid.Empty, "DefaultCategoriesCreated", RequireUserId(), $"Added default expense categories for tenant {tenant}.");
            await Db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
    }

    public async Task<ExpenseCategoryDetails> CreateCategoryAsync(CreateExpenseCategoryRequest request, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesCreate, ct); var actor = RequireUserId();
        var code = CleanRequired(request.CategoryCode, "Category code", 32).ToUpperInvariant(); var name = CleanRequired(request.Name, "Category name", 100, 2);
        if (request.ParentCategoryId == Guid.Empty) throw new OperationalOperationException("Choose a valid parent category.");
        if (request.ParentCategoryId.HasValue && !await Db.ExpenseCategories.AnyAsync(x => x.TenantId == tenant && x.Id == request.ParentCategoryId && x.IsActive, ct))
            throw new OperationalOperationException("Choose an active parent category from this dairy.");
        if (await Db.ExpenseCategories.AnyAsync(x => x.TenantId == tenant && x.CategoryCode == code, ct)) throw new OperationalOperationException("This expense category code already exists.");
        var row = new ExpenseCategory { TenantId = tenant, CategoryCode = code, Name = name, ParentCategoryId = request.ParentCategoryId, CreatedBy = actor };
        Touch(row); Db.ExpenseCategories.Add(row); AddAudit(tenant, "ExpenseCategory", row.Id, "Created", actor, $"{code}: {name}."); await Db.SaveChangesAsync(ct);
        return new(row.Id, row.CategoryCode, row.Name, row.ParentCategoryId, row.IsActive, Version(row.RowVersion));
    }

    public async Task<ExpenseCategoryDetails> UpdateCategoryAsync(Guid id, UpdateExpenseCategoryRequest request, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesCreate, ct); var actor = RequireUserId();
        var row = await Db.ExpenseCategories.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct) ?? throw new OperationalOperationException("Expense category not found.");
        CheckVersion(row.RowVersion, request.ExpectedRowVersion); row.Name = CleanRequired(request.Name, "Category name", 100, 2); row.IsActive = request.IsActive; Touch(row);
        AddAudit(tenant, "ExpenseCategory", row.Id, "Updated", actor, $"Name={row.Name}; active={row.IsActive}."); await Db.SaveChangesAsync(ct);
        return new(row.Id, row.CategoryCode, row.Name, row.ParentCategoryId, row.IsActive, Version(row.RowVersion));
    }

    public async Task<IReadOnlyList<ExpenseVendorDetails>> GetVendorsAsync(string? search, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesView, ct);
        var query = Db.InventorySuppliers.AsNoTracking().Where(x => x.TenantId == tenant);
        if (!string.IsNullOrWhiteSpace(search)) { var term = search.Trim(); query = query.Where(x => x.Name.Contains(term) || x.SupplierCode.Contains(term)); }
        return await query.OrderBy(x => x.Name).Take(200).Select(x => new ExpenseVendorDetails(x.Id, x.SupplierCode, x.Name, x.Phone, x.TaxRegistrationNumber, x.IsActive)).ToListAsync(ct);
    }

    public async Task<ExpenseVendorDetails> CreateVendorAsync(CreateExpenseVendorRequest request, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesCreate, ct); var actor = RequireUserId();
        var code = CleanRequired(request.SupplierCode, "Vendor code", 40).ToUpperInvariant();
        if (await Db.InventorySuppliers.AnyAsync(x => x.TenantId == tenant && x.SupplierCode == code, ct)) throw new OperationalOperationException("A vendor with this code already exists.");
        var row = new InventorySupplier { TenantId = tenant, SupplierCode = code, Name = CleanRequired(request.Name, "Vendor name", 160, 2),
            Phone = CleanOptional(request.Phone), Address = CleanOptional(request.Address), TaxRegistrationNumber = CleanOptional(request.TaxRegistrationNumber), CreatedBy = actor };
        Touch(row); Db.InventorySuppliers.Add(row); AddAudit(tenant, "InventorySupplier", row.Id, "ExpenseVendorCreated", actor, $"{row.SupplierCode}: {row.Name}."); await Db.SaveChangesAsync(ct);
        return new(row.Id, row.SupplierCode, row.Name, row.Phone, row.TaxRegistrationNumber, row.IsActive);
    }

    public async Task<IReadOnlyList<ExpenseVehicleDetails>> GetVehiclesAsync(CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesView, ct);
        return await Db.ExpenseVehicles.AsNoTracking().Where(x => x.TenantId == tenant).OrderBy(x => x.VehicleCode)
            .Select(x => new ExpenseVehicleDetails(x.Id, x.VehicleCode, x.RegistrationNumber, x.Description, x.IsActive, Version(x.RowVersion))).ToListAsync(ct);
    }

    public async Task<ExpenseVehicleDetails> CreateVehicleAsync(CreateExpenseVehicleRequest request, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesCreate, ct); var actor = RequireUserId();
        var code = CleanRequired(request.VehicleCode, "Vehicle code", 32).ToUpperInvariant(); var registration = CleanRequired(request.RegistrationNumber, "Registration number", 32).ToUpperInvariant();
        if (await Db.ExpenseVehicles.AnyAsync(x => x.TenantId == tenant && (x.VehicleCode == code || x.RegistrationNumber == registration), ct))
            throw new OperationalOperationException("This vehicle code or registration number already exists.");
        var row = new ExpenseVehicle { TenantId = tenant, VehicleCode = code, RegistrationNumber = registration, Description = CleanOptional(request.Description), CreatedBy = actor };
        Touch(row); Db.ExpenseVehicles.Add(row); AddAudit(tenant, "ExpenseVehicle", row.Id, "Created", actor, $"{code}; {registration}."); await Db.SaveChangesAsync(ct);
        return new(row.Id, row.VehicleCode, row.RegistrationNumber, row.Description, row.IsActive, Version(row.RowVersion));
    }

    public async Task<ExpensePage> SearchExpensesAsync(DateOnly? from, DateOnly? to, Guid? categoryId, Guid? centreId,
        Guid? routeId, Guid? vehicleId, DairyExpenseStatus? status, string? search, int page, int pageSize, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesView, ct);
        if (page < 1 || pageSize is < 1 or > 100) throw new OperationalOperationException("Page must be positive and page size must be between 1 and 100.");
        if (from.HasValue && to.HasValue && to < from) throw new OperationalOperationException("End date must be on or after start date.");
        var query = Db.DairyExpenses.AsNoTracking().Where(x => x.TenantId == tenant);
        query = await ScopeExpensesToManagerCentresAsync(tenant, query, ct);
        await EnsureExpenseCentreAccessAsync(tenant, centreId, ct);
        if (from.HasValue) query = query.Where(x => x.ExpenseDate >= from);
        if (to.HasValue) query = query.Where(x => x.ExpenseDate <= to);
        if (categoryId.HasValue) query = query.Where(x => x.CategoryId == categoryId);
        if (status.HasValue) query = query.Where(x => x.Status == status);
        if (centreId.HasValue) query = query.Where(x => Db.ExpenseAllocations.Any(a => a.TenantId == tenant && a.ExpenseId == x.Id && a.CentreId == centreId));
        if (routeId.HasValue) query = query.Where(x => Db.ExpenseAllocations.Any(a => a.TenantId == tenant && a.ExpenseId == x.Id && a.RouteId == routeId));
        if (vehicleId.HasValue) query = query.Where(x => Db.ExpenseAllocations.Any(a => a.TenantId == tenant && a.ExpenseId == x.Id && a.VehicleId == vehicleId));
        if (!string.IsNullOrWhiteSpace(search)) { var term = search.Trim(); query = query.Where(x => x.ExpenseNumber.Contains(term) || (x.Description != null && x.Description.Contains(term))); }
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.ExpenseDate).ThenByDescending(x => x.ExpenseNumber).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var ids = rows.Select(x => x.Id).ToArray();
        var categoryIds = rows.Select(x => x.CategoryId).Distinct().ToArray();
        var vendorIds = rows.Where(x => x.VendorId.HasValue).Select(x => x.VendorId!.Value).Distinct().ToArray();
        var cats = categoryIds.Length == 0 ? new Dictionary<Guid, ExpenseCategory>()
            : await Db.ExpenseCategories.AsNoTracking().Where(x => x.TenantId == tenant && categoryIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var vendors = vendorIds.Length == 0 ? new Dictionary<Guid, string>()
            : await Db.InventorySuppliers.AsNoTracking().Where(x => x.TenantId == tenant && vendorIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var paid = await GetNetPaymentsByExpenseAsync(tenant, ids, ct);
        var adjustments = await GetApprovedAdjustmentTotalsAsync(tenant, ids, ct);
        var allocations = await GetAllocationLabelsAsync(tenant, ids, ct);
        var items = rows.Select(row =>
        {
            var effective = Math.Max(0m, row.TotalAmount + adjustments.GetValueOrDefault(row.Id)); var settled = paid.GetValueOrDefault(row.Id);
            return new DairyExpenseListItem(row.Id, row.ExpenseNumber, row.ExpenseDate, cats.GetValueOrDefault(row.CategoryId)?.Name ?? "",
                row.VendorId.HasValue ? vendors.GetValueOrDefault(row.VendorId.Value) : null, row.Description, row.AmountBeforeTax, row.TaxAmount,
                effective, settled, Math.Max(0m, effective - settled), GetPaymentStatus(effective, settled), row.Status,
                allocations.GetValueOrDefault(row.Id)?.FirstOrDefault()?.CentreId, allocations.GetValueOrDefault(row.Id)?.FirstOrDefault()?.CentreCode,
                allocations.GetValueOrDefault(row.Id)?.FirstOrDefault()?.RouteId, allocations.GetValueOrDefault(row.Id)?.FirstOrDefault()?.RouteName,
                allocations.GetValueOrDefault(row.Id)?.FirstOrDefault()?.VehicleCode);
        }).ToArray();
        return new(items, page, pageSize, total);
    }

    public async Task<DairyExpenseDetails?> GetExpenseAsync(Guid id, CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesView, ct);
        var row = await Db.DairyExpenses.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct);
        if (row is null) return null;
        await EnsureExpenseAccessAsync(tenant, row.Id, ct);
        return await GetDetailsAsync(tenant, row, ct);
    }

    private async Task<DairyExpenseDetails> GetDetailsAsync(Guid tenant, DairyExpense row, CancellationToken ct)
    {
        var categoryName = await Db.ExpenseCategories.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == row.CategoryId).Select(x => x.Name).SingleAsync(ct);
        var vendor = row.VendorId.HasValue ? await Db.InventorySuppliers.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == row.VendorId).Select(x => x.Name).SingleOrDefaultAsync(ct) : null;
        var paid = (await GetNetPaymentsByExpenseAsync(tenant, [row.Id], ct)).GetValueOrDefault(row.Id);
        var adjustment = (await GetApprovedAdjustmentTotalsAsync(tenant, [row.Id], ct)).GetValueOrDefault(row.Id);
        var effectiveTotal = Math.Max(0m, row.TotalAmount + adjustment);
        var allocations = (await GetAllocationLabelsAsync(tenant, [row.Id], ct)).GetValueOrDefault(row.Id) ?? [];
        var payments = await Db.ExpensePayments.AsNoTracking().Where(x => x.TenantId == tenant && x.ExpenseId == row.Id)
            .OrderBy(x => x.PaymentDate).ThenBy(x => x.CreatedAtUtc).ToListAsync(ct);
        var paymentIds = payments.Select(x => x.Id).ToArray();
        var reversals = paymentIds.Length == 0 ? [] : await Db.ExpensePaymentReversals.AsNoTracking().Where(x => x.TenantId == tenant && paymentIds.Contains(x.PaymentId))
            .GroupBy(x => x.PaymentId).Select(g => new { PaymentId = g.Key, Amount = g.Sum(x => x.Amount) }).ToDictionaryAsync(x => x.PaymentId, x => x.Amount, ct);
        var paymentDetails = payments.Select(x => new ExpensePaymentDetails(x.Id, x.ExpenseId, x.PaymentDate, x.Amount, x.Method,
            x.PaymentReference, reversals.GetValueOrDefault(x.Id), x.RecordedBy, x.CreatedAtUtc)).ToArray();
        var adjustments = await Db.ExpenseAdjustments.AsNoTracking().Where(x => x.TenantId == tenant && x.ExpenseId == row.Id)
            .OrderBy(x => x.RequestedAtUtc).Select(x => new ExpenseAdjustmentDetails(x.Id, x.ExpenseId, x.Kind, x.Amount, x.Reason, x.Status,
                x.RequestedBy, x.RequestedAtUtc, x.ReviewedBy, x.ReviewedAtUtc, Version(x.RowVersion))).ToListAsync(ct);
        var attachments = await Db.ExpenseAttachments.AsNoTracking().Where(x => x.TenantId == tenant && x.ExpenseId == row.Id)
            .OrderBy(x => x.UploadedAtUtc).Select(x => new ExpenseAttachmentDetails(x.Id, x.OriginalFileName, x.ContentType, x.LengthBytes,
                x.ScanStatus, x.UploadedBy, x.UploadedAtUtc)).ToListAsync(ct);
        var history = await Db.ExpenseApprovalHistories.AsNoTracking().Where(x => x.TenantId == tenant && x.ExpenseId == row.Id)
            .OrderBy(x => x.PerformedAtUtc).Select(x => new ExpenseApprovalHistoryDetails(x.Id, x.FromStatus, x.ToStatus, x.Reason,
                x.WasOverBudget, x.BudgetSnapshotJson, x.PerformedBy, x.PerformedAtUtc)).ToListAsync(ct);
        return new(row.Id, row.ExpenseNumber, row.ExpenseDate, row.CategoryId, categoryName, row.VendorId, vendor,
            row.Description, row.AmountBeforeTax, row.TaxAmount, effectiveTotal, paid, Math.Max(0m, effectiveTotal - paid),
            GetPaymentStatus(effectiveTotal, paid), row.Status, row.SourceType, Version(row.RowVersion), row.CreatedBy,
            row.CreatedAtUtc, allocations, paymentDetails, adjustments, attachments, history);
    }

    private static ExpensePaymentStatus? GetPaymentStatus(decimal amount, decimal paid)
        => amount <= 0 ? null : paid <= 0 ? ExpensePaymentStatus.Unpaid : paid >= amount ? ExpensePaymentStatus.Paid : ExpensePaymentStatus.PartiallyPaid;

    private async Task<Dictionary<Guid, decimal>> GetNetPaymentsByExpenseAsync(Guid tenant, Guid[] expenseIds, CancellationToken ct)
    {
        if (expenseIds.Length == 0) return [];
        var payments = await Db.ExpensePayments.AsNoTracking().Where(x => x.TenantId == tenant && expenseIds.Contains(x.ExpenseId))
            .Select(x => new { x.Id, x.ExpenseId, x.Amount }).ToListAsync(ct);
        if (payments.Count == 0) return [];
        var ids = payments.Select(x => x.Id).ToArray();
        var reversed = await Db.ExpensePaymentReversals.AsNoTracking().Where(x => x.TenantId == tenant && ids.Contains(x.PaymentId))
            .GroupBy(x => x.PaymentId).Select(g => new { PaymentId = g.Key, Amount = g.Sum(x => x.Amount) }).ToDictionaryAsync(x => x.PaymentId, x => x.Amount, ct);
        return payments.GroupBy(x => x.ExpenseId).ToDictionary(g => g.Key, g => g.Sum(x => x.Amount - reversed.GetValueOrDefault(x.Id)));
    }

    private async Task<Dictionary<Guid, decimal>> GetApprovedAdjustmentTotalsAsync(Guid tenant, Guid[] ids, CancellationToken ct)
    {
        if (ids.Length == 0) return [];
        var rows = await Db.ExpenseAdjustments.AsNoTracking().Where(x => x.TenantId == tenant && ids.Contains(x.ExpenseId) && x.Status == ExpenseAdjustmentStatus.Approved)
            .GroupBy(x => x.ExpenseId).Select(g => new { Id = g.Key, Delta = g.Sum(x => x.Kind == ExpenseAdjustmentKind.Increase ? x.Amount : -x.Amount) }).ToListAsync(ct);
        return rows.ToDictionary(x => x.Id, x => x.Delta);
    }

    private async Task<Dictionary<Guid, List<ExpenseAllocationDetails>>> GetAllocationLabelsAsync(Guid tenant, Guid[] ids, CancellationToken ct)
    {
        if (ids.Length == 0) return [];
        var rows = await Db.ExpenseAllocations.AsNoTracking().Where(x => x.TenantId == tenant && ids.Contains(x.ExpenseId)).ToListAsync(ct);
        var centreIds = rows.Where(x => x.CentreId.HasValue).Select(x => x.CentreId!.Value).Distinct().ToArray();
        var routeIds = rows.Where(x => x.RouteId.HasValue).Select(x => x.RouteId!.Value).Distinct().ToArray();
        var vehicleIds = rows.Where(x => x.VehicleId.HasValue).Select(x => x.VehicleId!.Value).Distinct().ToArray();
        var centres = centreIds.Length == 0 ? new Dictionary<Guid, string>() : await Db.ChillingCentres.AsNoTracking().Where(x => x.TenantId == tenant && centreIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.CentreCode, ct);
        var routes = routeIds.Length == 0 ? new Dictionary<Guid, string>() : await Db.CollectionRoutes.AsNoTracking().Where(x => x.TenantId == tenant && routeIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.RouteName, ct);
        var vehicles = vehicleIds.Length == 0 ? new Dictionary<Guid, string>() : await Db.ExpenseVehicles.AsNoTracking().Where(x => x.TenantId == tenant && vehicleIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.VehicleCode, ct);
        return rows.GroupBy(x => x.ExpenseId).ToDictionary(g => g.Key, g => g.Select(x => new ExpenseAllocationDetails(x.Id,
            x.CentreId, x.CentreId.HasValue ? centres.GetValueOrDefault(x.CentreId.Value) : null, x.RouteId,
            x.RouteId.HasValue ? routes.GetValueOrDefault(x.RouteId.Value) : null, x.VehicleId,
            x.VehicleId.HasValue ? vehicles.GetValueOrDefault(x.VehicleId.Value) : null, x.AllocatedAmount)).ToList());
    }

    private async Task<DateOnly> TenantTodayAsync(Guid tenant, CancellationToken ct)
    {
        var timezone = (await GetOrCreateSettingsAsync(tenant, ct)).TimeZoneId;
        try { return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(timezone)).DateTime); }
        catch { return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata")).DateTime); }
    }

    private async Task<TimeZoneInfo> TenantTimeZoneAsync(Guid tenant, CancellationToken ct)
    {
        var timezone = (await GetOrCreateSettingsAsync(tenant, ct)).TimeZoneId;
        try { return TimeZoneInfo.FindSystemTimeZoneById(timezone); }
        catch { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"); }
    }

    public async Task<ExpenseDashboardSummary> GetDashboardAsync(CancellationToken ct)
    {
        var tenant = await RequireExpensePermissionAsync(TenantMilkCollectionPermission.ExpensesView, ct);
        var query = await ScopeExpensesToManagerCentresAsync(tenant, Db.DairyExpenses.AsNoTracking().Where(x => x.TenantId == tenant), ct);
        var rows = await query.ToListAsync(ct);
        var ids = rows.Select(x => x.Id).ToArray(); var paid = await GetNetPaymentsByExpenseAsync(tenant, ids, ct);
        var adjustments = await GetApprovedAdjustmentTotalsAsync(tenant, ids, ct);
        var pending = rows.Where(x => x.Status == DairyExpenseStatus.PendingApproval).Sum(x => x.TotalAmount);
        var approved = rows.Where(x => x.Status == DairyExpenseStatus.Approved).Sum(x => Math.Max(0m, x.TotalAmount + adjustments.GetValueOrDefault(x.Id)));
        var paidTotal = paid.Values.Sum();
        var month = await TenantTodayAsync(tenant, ct); var start = new DateOnly(month.Year, month.Month, 1);
        var overBudget = await GetOverBudgetExpenseIdsAsync(tenant, start, month, ct);
        return new(rows.Count(x => x.Status == DairyExpenseStatus.Draft), rows.Count(x => x.Status == DairyExpenseStatus.PendingApproval),
            rows.Count(x => x.Status == DairyExpenseStatus.Approved), approved, paidTotal, Math.Max(0m, approved - paidTotal), pending, overBudget.Count);
    }
}
