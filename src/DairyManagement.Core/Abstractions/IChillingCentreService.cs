using DairyManagement.Core.Contracts;

namespace DairyManagement.Core.Abstractions;

public interface IChillingCentreService
{
    Task<ChillingCentrePage> SearchCentresAsync(string? search, bool? isActive, int page, int pageSize, CancellationToken ct);
    Task<ChillingCentreDetails?> GetCentreAsync(Guid id, CancellationToken ct);
    Task<ChillingCentreDetails> CreateCentreAsync(CreateChillingCentreRequest request, CancellationToken ct);
    Task<ChillingCentreDetails?> UpdateCentreAsync(Guid id, UpdateChillingCentreRequest request, CancellationToken ct);
    Task<IReadOnlyList<ChillingCentreStaffDetails>> GetAssignableUsersAsync(Guid centreId, CancellationToken ct);
    Task<ChillingCentreStaffDetails> AssignStaffAsync(Guid centreId, AssignChillingCentreStaffRequest request, CancellationToken ct);
    Task<bool> RevokeStaffAsync(Guid centreId, Guid assignmentId, CancellationToken ct);
    Task<IReadOnlyList<MilkStorageTankDetails>> GetTanksAsync(Guid centreId, CancellationToken ct);
    Task<MilkStorageTankDetails> CreateTankAsync(Guid centreId, CreateMilkStorageTankRequest request, CancellationToken ct);
    Task<MilkStorageTankDetails?> UpdateTankAsync(Guid centreId, Guid tankId, UpdateMilkStorageTankRequest request, CancellationToken ct);
}
