using System.ComponentModel.DataAnnotations;

namespace DairyManagement.Core.Contracts;

public sealed record RoleAssignmentRequest([Required] string Role);
