using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Web.ViewModels;

public sealed class ChillingCentreIndexViewModel
{
    public ChillingCentrePage Page { get; set; } = new([], 1, 25, 0);
    public string? Search { get; set; }
    public bool? IsActive { get; set; }
}

public sealed class ChillingCentreEditViewModel
{
    public Guid Id { get; set; }
    [Required, StringLength(24, MinimumLength = 2)] public string CentreCode { get; set; } = "";
    [Required, StringLength(160, MinimumLength = 2)] public string CentreName { get; set; } = "";
    [StringLength(500)] public string? Address { get; set; }
    [StringLength(120)] public string? Village { get; set; }
    [StringLength(120)] public string? District { get; set; }
    [StringLength(100)] public string? State { get; set; }
    [Range(typeof(decimal), "-90", "90")] public decimal? Latitude { get; set; }
    [Range(typeof(decimal), "-180", "180")] public decimal? Longitude { get; set; }
    [StringLength(20)] public string? ContactNumber { get; set; }
    public bool IsActive { get; set; } = true;
    public string ExpectedRowVersion { get; set; } = "";

    public CreateChillingCentreRequest ToCreate() => new(CentreCode, CentreName, Address, Village, District, State, Latitude, Longitude, ContactNumber);
    public UpdateChillingCentreRequest ToUpdate() => new(CentreName, Address, Village, District, State, Latitude, Longitude,
        ContactNumber, IsActive, ExpectedRowVersion);

    public static ChillingCentreEditViewModel From(ChillingCentreDetails details) => new()
    {
        Id = details.Id, CentreCode = details.CentreCode, CentreName = details.CentreName, Address = details.Address,
        Village = details.Village, District = details.District, State = details.State,
        Latitude = details.Latitude, Longitude = details.Longitude, ContactNumber = details.ContactNumber,
        IsActive = details.IsActive, ExpectedRowVersion = details.RowVersion
    };
}

public sealed class ChillingStaffAssignmentForm
{
    [Required, StringLength(450)] public string UserId { get; set; } = "";
    [EnumDataType(typeof(ChillingCentreAssignmentType))] public ChillingCentreAssignmentType AssignmentType { get; set; }
}

public sealed class MilkStorageTankForm
{
    public Guid CentreId { get; set; }
    public Guid TankId { get; set; }
    [Required, StringLength(24, MinimumLength = 1)] public string TankCode { get; set; } = "";
    [Required, StringLength(120, MinimumLength = 1)] public string TankName { get; set; } = "";
    [Range(typeof(decimal), "0.001", "999999999")] public decimal CapacityLitres { get; set; }
    [EnumDataType(typeof(MilkTankCompatibilityPolicy))] public MilkTankCompatibilityPolicy CompatibilityPolicy { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsUnderMaintenance { get; set; }
    public string ExpectedRowVersion { get; set; } = "";

    public CreateMilkStorageTankRequest ToCreate() => new(TankCode, TankName, CapacityLitres, CompatibilityPolicy);
    public UpdateMilkStorageTankRequest ToUpdate() => new(TankName, CapacityLitres, CompatibilityPolicy,
        IsActive, IsUnderMaintenance, ExpectedRowVersion);

    public static MilkStorageTankForm From(MilkStorageTankDetails details) => new()
    {
        CentreId = details.ChillingCentreId, TankId = details.Id, TankCode = details.TankCode,
        TankName = details.TankName, CapacityLitres = details.CapacityLitres,
        CompatibilityPolicy = details.CompatibilityPolicy, IsActive = details.IsActive,
        IsUnderMaintenance = details.IsUnderMaintenance, ExpectedRowVersion = details.RowVersion
    };
}

public sealed class ChillingCentreDetailsPageViewModel
{
    public required ChillingCentreDetails Centre { get; init; }
    public IReadOnlyList<ChillingCentreStaffDetails> AssignableUsers { get; init; } = [];
    public bool CanManageStaff { get; init; }
    public bool CanManageTanks { get; init; }
    public MilkStorageTankForm NewTank { get; init; } = new();
}
