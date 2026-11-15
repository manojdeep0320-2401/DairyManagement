using Microsoft.AspNetCore.Identity;

namespace DairyManagement.Data.Identity;

public sealed class ApplicationRole : IdentityRole
{
    public string? Description { get; set; }
}
