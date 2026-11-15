using System.ComponentModel.DataAnnotations;

namespace DairyManagement.Web.ViewModels;

public sealed class FarmerFormViewModel
{
    [Required, StringLength(160, MinimumLength = 2)] public string FullName { get; set; } = "";
    [StringLength(160)] public string? FatherName { get; set; }
    [Required, StringLength(20)] public string MobileNumber { get; set; } = "";
    [StringLength(20)] public string? AlternateMobileNumber { get; set; }
    [StringLength(500)] public string? Address { get; set; }
    [Required, StringLength(120)] public string Village { get; set; } = "";
    [Required, StringLength(120)] public string District { get; set; } = "";
    [Required, StringLength(100)] public string State { get; set; } = "";
    [Required, RegularExpression("^[0-9]{6}$", ErrorMessage = "Enter a 6-digit Indian PIN code.")] public string Pincode { get; set; } = "";
    [Required] public DateOnly RegistrationDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    [StringLength(1000)] public string? Remarks { get; set; }
}
