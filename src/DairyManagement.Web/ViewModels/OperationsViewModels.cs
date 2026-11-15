using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Web.ViewModels;

public sealed class CollectorFormViewModel
{
    [Required, StringLength(160, MinimumLength = 2)] public string FullName { get; set; } = "";
    [StringLength(160)] public string? FatherName { get; set; }
    [Required, StringLength(20)] public string MobileNumber { get; set; } = "";
    [StringLength(20)] public string? AlternateMobileNumber { get; set; }
    [StringLength(500)] public string? Address { get; set; }
    [StringLength(120)] public string? Village { get; set; }
    [StringLength(120)] public string? District { get; set; }
    [StringLength(100)] public string? State { get; set; }
    [RegularExpression("^[0-9]{6}$")] public string? Pincode { get; set; }
    [DataType(DataType.Date)] public DateOnly JoiningDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public EmploymentType EmploymentType { get; set; } = EmploymentType.Regular;
    [StringLength(1000)] public string? Remarks { get; set; }
    public string? ApplicationUserId { get; set; }
}

public sealed class RouteFormViewModel
{
    [Required, StringLength(120, MinimumLength = 2)] public string RouteName { get; set; } = "";
    [StringLength(1000)] public string? Description { get; set; }
}

public sealed class VillageFormViewModel
{
    [Required, StringLength(120, MinimumLength = 2)] public string VillageName { get; set; } = "";
    [Required, StringLength(120)] public string District { get; set; } = "";
    [Required, StringLength(100)] public string State { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public sealed class AssignmentFormViewModel
{
    [Required] public Guid CollectorId { get; set; }
    [Required] public Guid RouteId { get; set; }
    public ShiftType ShiftType { get; set; } = ShiftType.Morning;
    [DataType(DataType.Date)] public DateOnly EffectiveFrom { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    [DataType(DataType.Date)] public DateOnly? EffectiveTo { get; set; }
}

public sealed class EndAssignmentViewModel
{
    [Required] public Guid Id { get; set; }
    [DataType(DataType.Date)] public DateOnly EffectiveTo { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
}
