using System.Security.Cryptography;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Farmers;

public sealed class FarmerOperationException(string message, bool isConflict = false) : Exception(message)
{
    public bool IsConflict { get; } = isConflict;
}

public sealed class FarmerManagementService(ApplicationDbContext db, ITenantContext tenantContext) : IFarmerManagementService
{
    public async Task<FarmerDashboardSummary> DashboardAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var query = db.Farmers.AsNoTracking().Where(farmer => farmer.TenantId == tenantId);
        var total = await query.CountAsync(cancellationToken);
        var active = await query.CountAsync(farmer => farmer.IsActive, cancellationToken);
        var recent = await query.OrderByDescending(farmer => farmer.RegistrationDate).ThenByDescending(farmer => farmer.CreatedAt)
            .Take(8).ToListAsync(cancellationToken);
        return new FarmerDashboardSummary(total, active, total - active, recent.Select(ToListItem).ToArray());
    }

    public async Task<FarmerPage> SearchAsync(string? search, string? village, bool? isActive, string? sortBy, bool descending, int page, int pageSize, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = db.Farmers.AsNoTracking().Where(farmer => farmer.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var normalizedMobile = IndianMobileNumber.TryNormalize(term, out var normalized) ? normalized : null;
            query = query.Where(farmer => farmer.FarmerCode.Contains(term)
                || farmer.FullName.Contains(term)
                || farmer.MobileNumber.Contains(term)
                || (normalizedMobile != null && farmer.MobileNumber.Contains(normalizedMobile)));
        }
        if (!string.IsNullOrWhiteSpace(village))
        {
            var villageName = village.Trim();
            query = query.Where(farmer => farmer.Village == villageName);
        }
        if (isActive.HasValue) query = query.Where(farmer => farmer.IsActive == isActive.Value);

        var totalCount = await query.CountAsync(cancellationToken);
        query = ApplySort(query, sortBy, descending);
        var offset = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        var rows = await query.Skip(offset).Take(pageSize).ToListAsync(cancellationToken);
        return new FarmerPage(rows.Select(ToListItem).ToArray(), page, pageSize, totalCount);
    }

    public async Task<FarmerDetails?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var farmer = await db.Farmers.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id && item.TenantId == tenantId, cancellationToken);
        return farmer is null ? null : ToDetails(farmer);
    }

    public async Task<FarmerDetails> CreateAsync(CreateFarmerRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var userId = RequireUserId();
        ValidateRegistrationDate(request.RegistrationDate);
        var mobile = NormalizeRequiredMobile(request.MobileNumber);
        var alternateMobile = NormalizeOptionalMobile(request.AlternateMobileNumber);
        if (await ActiveMobileExistsAsync(tenantId, mobile, null, cancellationToken))
            throw new FarmerOperationException("An active farmer with this mobile number already exists in this dairy.", isConflict: true);

        var farmer = new Farmer
        {
            TenantId = tenantId,
            FarmerCode = GenerateFarmerCode(),
            FullName = request.FullName.Trim(),
            FatherName = CleanOptional(request.FatherName),
            MobileNumber = mobile,
            AlternateMobileNumber = alternateMobile,
            Address = CleanOptional(request.Address),
            Village = request.Village.Trim(),
            District = request.District.Trim(),
            State = request.State.Trim(),
            Pincode = request.Pincode.Trim(),
            RegistrationDate = request.RegistrationDate,
            Remarks = CleanOptional(request.Remarks),
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedBy = userId
        };
        db.Farmers.Add(farmer);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsActiveMobileIndexViolation(exception))
        {
            db.Entry(farmer).State = EntityState.Detached;
            throw new FarmerOperationException("An active farmer with this mobile number already exists in this dairy.", isConflict: true);
        }
        return ToDetails(farmer);
    }

    public async Task<FarmerDetails?> UpdateAsync(Guid id, UpdateFarmerRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var userId = RequireUserId();
        var farmer = await db.Farmers.SingleOrDefaultAsync(item => item.Id == id && item.TenantId == tenantId, cancellationToken);
        if (farmer is null) return null;
        ValidateRegistrationDate(request.RegistrationDate);
        var mobile = NormalizeRequiredMobile(request.MobileNumber);
        if (farmer.IsActive && await ActiveMobileExistsAsync(tenantId, mobile, id, cancellationToken))
            throw new FarmerOperationException("An active farmer with this mobile number already exists in this dairy.", isConflict: true);

        farmer.FullName = request.FullName.Trim();
        farmer.FatherName = CleanOptional(request.FatherName);
        farmer.MobileNumber = mobile;
        farmer.AlternateMobileNumber = NormalizeOptionalMobile(request.AlternateMobileNumber);
        farmer.Address = CleanOptional(request.Address);
        farmer.Village = request.Village.Trim();
        farmer.District = request.District.Trim();
        farmer.State = request.State.Trim();
        farmer.Pincode = request.Pincode.Trim();
        farmer.RegistrationDate = request.RegistrationDate;
        farmer.Remarks = CleanOptional(request.Remarks);
        farmer.UpdatedAt = DateTimeOffset.UtcNow;
        farmer.UpdatedBy = userId;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsActiveMobileIndexViolation(exception))
        {
            throw new FarmerOperationException("An active farmer with this mobile number already exists in this dairy.");
        }
        return ToDetails(farmer);
    }

    public async Task<bool> SetStatusAsync(Guid id, bool isActive, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenantId();
        var userId = RequireUserId();
        var farmer = await db.Farmers.SingleOrDefaultAsync(item => item.Id == id && item.TenantId == tenantId, cancellationToken);
        if (farmer is null) return false;
        if (farmer.IsActive == isActive) return true;
        if (isActive && await ActiveMobileExistsAsync(tenantId, farmer.MobileNumber, id, cancellationToken))
            throw new FarmerOperationException("Another active farmer in this dairy already uses this mobile number.", isConflict: true);

        farmer.IsActive = isActive;
        farmer.UpdatedAt = DateTimeOffset.UtcNow;
        farmer.UpdatedBy = userId;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsActiveMobileIndexViolation(exception))
        {
            throw new FarmerOperationException("Another active farmer in this dairy already uses this mobile number.", isConflict: true);
        }
        return true;
    }

    private Guid RequireTenantId()
    {
        if (tenantContext.IsPlatformAdmin || !tenantContext.TenantId.HasValue)
            throw new UnauthorizedAccessException("A dairy tenant is required to access farmer records.");
        return tenantContext.TenantId.Value;
    }

    private string RequireUserId() => tenantContext.UserId
        ?? throw new UnauthorizedAccessException("An authenticated user is required to manage farmer records.");

    private Task<bool> ActiveMobileExistsAsync(Guid tenantId, string mobile, Guid? exceptId, CancellationToken cancellationToken) =>
        db.Farmers.AnyAsync(farmer => farmer.TenantId == tenantId && farmer.IsActive
            && farmer.MobileNumber == mobile && (!exceptId.HasValue || farmer.Id != exceptId.Value), cancellationToken);

    private static IQueryable<Farmer> ApplySort(IQueryable<Farmer> query, string? sortBy, bool descending)
    {
        var key = sortBy?.Trim().ToLowerInvariant();
        return (key, descending) switch
        {
            ("code", false) => query.OrderBy(farmer => farmer.FarmerCode),
            ("code", true) => query.OrderByDescending(farmer => farmer.FarmerCode),
            ("mobile", false) => query.OrderBy(farmer => farmer.MobileNumber),
            ("mobile", true) => query.OrderByDescending(farmer => farmer.MobileNumber),
            ("village", false) => query.OrderBy(farmer => farmer.Village).ThenBy(farmer => farmer.FullName),
            ("village", true) => query.OrderByDescending(farmer => farmer.Village).ThenBy(farmer => farmer.FullName),
            ("registrationdate", false) => query.OrderBy(farmer => farmer.RegistrationDate).ThenBy(farmer => farmer.FarmerCode),
            ("registrationdate", true) => query.OrderByDescending(farmer => farmer.RegistrationDate).ThenBy(farmer => farmer.FarmerCode),
            ("status", false) => query.OrderBy(farmer => farmer.IsActive).ThenBy(farmer => farmer.FullName),
            ("status", true) => query.OrderByDescending(farmer => farmer.IsActive).ThenBy(farmer => farmer.FullName),
            ("name", true) => query.OrderByDescending(farmer => farmer.FullName),
            _ => query.OrderBy(farmer => farmer.FullName)
        };
    }

    private static string NormalizeRequiredMobile(string input) => IndianMobileNumber.TryNormalize(input, out var normalized)
        ? normalized
        : throw new FarmerOperationException("Enter a valid Indian mobile number with 10 digits.");

    private static string? NormalizeOptionalMobile(string? input) => string.IsNullOrWhiteSpace(input)
        ? null
        : NormalizeRequiredMobile(input);

    private static void ValidateRegistrationDate(DateOnly date)
    {
        if (date < new DateOnly(1900, 1, 1) || date > DateOnly.FromDateTime(DateTime.UtcNow))
            throw new FarmerOperationException("Registration date must be between 01-01-1900 and today.");
    }

    private static string GenerateFarmerCode() => $"F-{Convert.ToHexString(RandomNumberGenerator.GetBytes(6))}";

    private static string? CleanOptional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool IsActiveMobileIndexViolation(DbUpdateException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
            if (current.Message.Contains("UX_Farmers_TenantId_MobileNumber_Active", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static FarmerListItem ToListItem(Farmer farmer) =>
        new(farmer.Id, farmer.FarmerCode, farmer.FullName, farmer.MobileNumber, farmer.Village, farmer.RegistrationDate, farmer.IsActive);

    private static FarmerDetails ToDetails(Farmer farmer) =>
        new(farmer.Id, farmer.FarmerCode, farmer.FullName, farmer.FatherName, farmer.MobileNumber,
            farmer.AlternateMobileNumber, farmer.Address, farmer.Village, farmer.District, farmer.State,
            farmer.Pincode, farmer.RegistrationDate, farmer.IsActive, farmer.Remarks, farmer.CreatedAt,
            farmer.UpdatedAt);
}

public static class IndianMobileNumber
{
    public static bool TryNormalize(string? value, out string normalized)
    {
        normalized = "";
        if (string.IsNullOrWhiteSpace(value)) return false;
        var digits = new string(value.Where(character => character is >= '0' and <= '9').ToArray());
        if (digits.Length == 12 && digits.StartsWith("91", StringComparison.Ordinal)) digits = digits[2..];
        else if (digits.Length == 11 && digits[0] == '0') digits = digits[1..];
        if (digits.Length != 10 || digits[0] is < '6' or > '9') return false;
        normalized = $"+91{digits}";
        return true;
    }
}
