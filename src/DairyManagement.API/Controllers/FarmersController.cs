using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Security;
using DairyManagement.Data.Farmers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DairyManagement.API.Controllers;

[ApiController, Authorize(Policy = DairyPolicies.ManageFarmers)]
[Route("api/v1/farmers")]
[DairyManagement.Core.Security.SaasFeature("FARMER_MANAGEMENT")]
public sealed class FarmersController(IFarmerManagementService farmers, IFarmerWorkbookService workbooks) : ControllerBase
{
    [HttpGet]
    public Task<ActionResult<FarmerPage>> List([FromQuery] string? search, [FromQuery] string? village,
        [FromQuery] bool? isActive, [FromQuery] string? sortBy, [FromQuery] bool descending = false,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default) =>
        SearchCore(search, village, isActive, sortBy, descending, page, pageSize, cancellationToken);

    [HttpGet("search")]
    public Task<ActionResult<FarmerPage>> Search([FromQuery] string? search, [FromQuery] string? village,
        [FromQuery] bool? isActive, [FromQuery] string? sortBy, [FromQuery] bool descending = false,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default) =>
        SearchCore(search, village, isActive, sortBy, descending, page, pageSize, cancellationToken);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<FarmerDetails>> Get(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var farmer = await farmers.GetAsync(id, cancellationToken);
            return farmer is null ? NotFound() : Ok(farmer);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<ActionResult<FarmerDetails>> Create(CreateFarmerRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var farmer = await farmers.CreateAsync(request, cancellationToken);
            return CreatedAtAction(nameof(Get), new { id = farmer.Id }, farmer);
        }
        catch (FarmerOperationException exception) { return exception.IsConflict ? Conflict(new { message = exception.Message }) : BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<FarmerDetails>> Update(Guid id, UpdateFarmerRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var farmer = await farmers.UpdateAsync(id, request, cancellationToken);
            return farmer is null ? NotFound() : Ok(farmer);
        }
        catch (FarmerOperationException exception) { return exception.IsConflict ? Conflict(new { message = exception.Message }) : BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, FarmerStatusRequest request, CancellationToken cancellationToken)
    {
        try { return await farmers.SetStatusAsync(id, request.IsActive, cancellationToken) ? NoContent() : NotFound(); }
        catch (FarmerOperationException exception) { return exception.IsConflict ? Conflict(new { message = exception.Message }) : BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<FarmerImportSummary>> Import([FromForm] IFormFile? workbook,
        CancellationToken cancellationToken)
    {
        if (workbook is null || workbook.Length is 0 or > 10_000_000
            || !Path.GetExtension(workbook.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Choose a non-empty .xlsx workbook smaller than 10 MB." });
        try
        {
            await using var stream = workbook.OpenReadStream();
            return Ok(await workbooks.ImportAsync(stream, cancellationToken));
        }
        catch (FarmerWorkbookException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("import-template")]
    public IActionResult ImportTemplate()
    {
        Response.Headers.CacheControl = "private, no-store, max-age=0";
        return File(workbooks.CreateTemplate(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "farmer-import-template.xlsx");
    }

    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] string? search, [FromQuery] string? village,
        [FromQuery] bool? isActive, CancellationToken cancellationToken)
    {
        try
        {
            var bytes = await workbooks.ExportAsync(search, village, isActive, cancellationToken);
            Response.Headers.CacheControl = "private, no-store, max-age=0";
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "farmers.xlsx");
        }
        catch (FarmerWorkbookException exception) { return BadRequest(new { message = exception.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    private async Task<ActionResult<FarmerPage>> SearchCore(string? search, string? village, bool? isActive,
        string? sortBy, bool descending, int page, int pageSize, CancellationToken cancellationToken)
    {
        try { return Ok(await farmers.SearchAsync(search, village, isActive, sortBy, descending, page, pageSize, cancellationToken)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
