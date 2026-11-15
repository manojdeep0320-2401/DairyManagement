using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.ManageQualitySettings)]
[Route("api/v1/quality")]
[DairyManagement.Core.Security.SaasFeature("MILK_QUALITY")]
public sealed class MilkQualityConfigurationController(IMilkQualityConfigurationService quality) : ControllerBase
{
    [HttpGet("configuration")]
    public async Task<ActionResult<IReadOnlyList<TenantQualityConfigurationDetails>>> ConfigurationHistory(CancellationToken ct) =>
        await Run(() => quality.GetConfigurationHistoryAsync(ct));

    [HttpGet("configuration/effective")]
    public Task<IActionResult> ConfigurationForDate([FromQuery] DateOnly businessDate, CancellationToken ct) =>
        RunNullable(() => quality.GetConfigurationForDateAsync(businessDate, ct));

    [HttpPost("configuration")]
    public async Task<ActionResult<TenantQualityConfigurationDetails>> CreateConfigurationVersion(
        [FromBody] TenantQualityConfigurationRequest request, CancellationToken ct) =>
        await Run(() => quality.CreateConfigurationVersionAsync(request, ct), true);

    [HttpGet("standards")]
    public async Task<ActionResult<IReadOnlyList<MilkQualityStandardDetails>>> Standards(
        [FromQuery] MilkType? milkType, [FromQuery] MilkQualityStandardStatus? status, CancellationToken ct) =>
        await Run(() => quality.GetStandardsAsync(milkType, status, ct));

    [HttpGet("standards/{id:guid}")]
    public Task<IActionResult> Standard(Guid id, CancellationToken ct) => RunNullable(() => quality.GetStandardAsync(id, ct));

    [HttpGet("standards/effective")]
    public Task<IActionResult> EffectiveStandard(
        [FromQuery] MilkType milkType, [FromQuery] DateOnly businessDate, CancellationToken ct)
        => RunNullable(() => quality.GetEffectiveStandardAsync(milkType, businessDate, ct));

    [HttpPost("standards")]
    public async Task<ActionResult<MilkQualityStandardDetails>> CreateStandardDraft(
        [FromBody] MilkQualityStandardRequest request, CancellationToken ct) =>
        await Run(() => quality.CreateStandardDraftAsync(request, ct), true);

    [HttpPut("standards/{id:guid}")]
    public async Task<ActionResult<MilkQualityStandardDetails>> UpdateStandardDraft(Guid id,
        [FromBody] MilkQualityStandardRequest request, CancellationToken ct) =>
        await Run(() => quality.UpdateStandardDraftAsync(id, request, ct));

    [HttpPost("standards/{id:guid}/approve")]
    public async Task<ActionResult<MilkQualityStandardDetails>> ApproveStandard(Guid id,
        [FromBody] MilkQualityStandardApprovalRequest request, CancellationToken ct) =>
        await Run(() => quality.ApproveStandardAsync(id, request, ct));

    [HttpPost("standards/{id:guid}/retire")]
    public async Task<ActionResult<MilkQualityStandardDetails>> RetireStandard(Guid id,
        [FromBody] RetireMilkQualityStandardRequest request, CancellationToken ct) =>
        await Run(() => quality.RetireStandardAsync(id, request, ct));

    private async Task<ActionResult<T>> Run<T>(Func<Task<T>> operation, bool created = false)
    {
        try
        {
            var value = await operation();
            return created ? Created(string.Empty, value) : Ok(value);
        }
        catch (OperationalOperationException ex)
        {
            return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    private async Task<IActionResult> RunNullable<T>(Func<Task<T?>> operation) where T : class
    {
        try
        {
            var value = await operation();
            return value is null ? NotFound() : Ok(value);
        }
        catch (OperationalOperationException ex)
        {
            return ex.IsConflict ? Conflict(new { message = ex.Message }) : BadRequest(new { message = ex.Message });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
