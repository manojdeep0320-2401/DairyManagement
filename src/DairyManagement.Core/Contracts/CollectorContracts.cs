using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record CreateCollectorRequest(
    [Required, StringLength(160, MinimumLength = 2)] string FullName,
    [StringLength(160)] string? FatherName,
    [Required, StringLength(20)] string MobileNumber,
    [StringLength(20)] string? AlternateMobileNumber,
    [StringLength(500)] string? Address,
    [StringLength(120)] string? Village,
    [StringLength(120)] string? District,
    [StringLength(100)] string? State,
    [RegularExpression("^[0-9]{6}$")] string? Pincode,
    DateOnly JoiningDate,
    [EnumDataType(typeof(EmploymentType))] EmploymentType EmploymentType,
    [StringLength(1000)] string? Remarks,
    string? ApplicationUserId);

public sealed record UpdateCollectorRequest(
    [Required, StringLength(160, MinimumLength = 2)] string FullName,
    [StringLength(160)] string? FatherName,
    [Required, StringLength(20)] string MobileNumber,
    [StringLength(20)] string? AlternateMobileNumber,
    [StringLength(500)] string? Address,
    [StringLength(120)] string? Village,
    [StringLength(120)] string? District,
    [StringLength(100)] string? State,
    [RegularExpression("^[0-9]{6}$")] string? Pincode,
    DateOnly JoiningDate,
    [EnumDataType(typeof(EmploymentType))] EmploymentType EmploymentType,
    [StringLength(1000)] string? Remarks,
    string? ApplicationUserId);

public sealed record CollectorStatusRequest(bool IsActive);

public sealed record OperationalAuditEntry(Guid Id, string Action, string PerformedBy, DateTimeOffset Timestamp, string? Details);

public sealed record CollectorRouteSummary(
    Guid CollectorId,
    Guid AssignmentId,
    Guid RouteId,
    string RouteCode,
    string RouteName,
    ShiftType ShiftType,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive,
    IReadOnlyList<RouteVillageItem> Villages);

public sealed record CollectorListItem(
    Guid Id,
    string CollectorCode,
    string FullName,
    string MobileNumber,
    string? Village,
    DateOnly JoiningDate,
    EmploymentType EmploymentType,
    bool IsActive,
    IReadOnlyList<CollectorRouteSummary> AssignedRoutes);

public sealed record CollectorDetails(
    Guid Id,
    string CollectorCode,
    string? ApplicationUserId,
    string FullName,
    string? FatherName,
    string MobileNumber,
    string? AlternateMobileNumber,
    string? Address,
    string? Village,
    string? District,
    string? State,
    string? Pincode,
    DateOnly JoiningDate,
    EmploymentType EmploymentType,
    bool IsActive,
    string? Remarks,
    DateTimeOffset CreatedAt,
    string CreatedBy,
    DateTimeOffset? UpdatedAt,
    string? UpdatedBy,
    IReadOnlyList<CollectorRouteSummary> Assignments,
    IReadOnlyList<OperationalAuditEntry> History);

public sealed record CollectorPage(IReadOnlyList<CollectorListItem> Items, int Page, int PageSize, int TotalCount);
public sealed record CollectorDashboardSummary(int TotalCount, int ActiveCount, int InactiveCount, int CurrentAssignments);

public sealed record CreateRouteRequest(
    [Required, StringLength(120, MinimumLength = 2)] string RouteName,
    [StringLength(1000)] string? Description);

public sealed record UpdateRouteRequest(
    [Required, StringLength(120, MinimumLength = 2)] string RouteName,
    [StringLength(1000)] string? Description);

public sealed record RouteStatusRequest(bool IsActive);
public sealed record RouteVillageRequest(Guid VillageId, [Range(1, 10000)] int StopOrder);
public sealed record UpdateRouteVillageRequest([Range(1, 10000)] int StopOrder, bool IsActive);

public sealed record RouteVillageItem(Guid VillageId, string VillageName, string District, string State, int StopOrder, bool IsActive);
public sealed record RouteCollectorItem(Guid CollectorId, string CollectorCode, string FullName, ShiftType ShiftType, DateOnly EffectiveFrom, DateOnly? EffectiveTo, bool IsActive);
public sealed record RouteListItem(Guid Id, string RouteCode, string RouteName, bool IsActive, int VillageCount, int ActiveCollectorCount);
public sealed record RouteDetails(Guid Id, string RouteCode, string RouteName, string? Description, bool IsActive, DateTimeOffset CreatedAt, string CreatedBy, DateTimeOffset? UpdatedAt, string? UpdatedBy, IReadOnlyList<RouteVillageItem> Villages, IReadOnlyList<RouteCollectorItem> Collectors, IReadOnlyList<OperationalAuditEntry> History);
public sealed record RoutePage(IReadOnlyList<RouteListItem> Items, int Page, int PageSize, int TotalCount);

public sealed record CreateVillageRequest(
    [Required, StringLength(120, MinimumLength = 2)] string VillageName,
    [Required, StringLength(120)] string District,
    [Required, StringLength(100)] string State);

public sealed record UpdateVillageRequest(
    [Required, StringLength(120, MinimumLength = 2)] string VillageName,
    [Required, StringLength(120)] string District,
    [Required, StringLength(100)] string State,
    bool IsActive);

public sealed record VillageListItem(Guid Id, string VillageName, string District, string State, bool IsActive, int ActiveRouteCount);
public sealed record VillagePage(IReadOnlyList<VillageListItem> Items, int Page, int PageSize, int TotalCount);

public sealed record CreateCollectorRouteAssignmentRequest(
    Guid CollectorId,
    Guid RouteId,
    [EnumDataType(typeof(ShiftType))] ShiftType ShiftType,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo);

public sealed record EndCollectorRouteAssignmentRequest(DateOnly EffectiveTo);

public sealed record CollectorRouteAssignmentItem(
    Guid Id,
    Guid CollectorId,
    string CollectorCode,
    string CollectorName,
    Guid RouteId,
    string RouteCode,
    string RouteName,
    ShiftType ShiftType,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive,
    DateTimeOffset CreatedAt,
    string CreatedBy);

public sealed record CollectorRouteAssignmentPage(IReadOnlyList<CollectorRouteAssignmentItem> Items, int Page, int PageSize, int TotalCount);
