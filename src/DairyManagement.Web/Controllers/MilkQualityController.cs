using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Operations;
using DairyManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Web.Controllers;

[Authorize(Policy = DairyPolicies.ViewMilkCollections)]
[DairyManagement.Core.Security.SaasFeature("MILK_QUALITY")]
public sealed class MilkQualityController(IMilkQualityService quality,
    ITenantMilkCollectionPermissionService permissions) : Controller
{
    public async Task<IActionResult> Alerts(DateOnly? from, DateOnly? to, int page = 1, CancellationToken ct = default)
    {
        try { return View(await quality.SearchAlertsAsync(from, to, page, 50, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); return View(Array.Empty<MilkQualityAlertDetails>()); }
    }

    public async Task<IActionResult> Index(DateOnly? from, DateOnly? to, bool unresolvedOnly = true, int page = 1,
        CancellationToken ct = default)
    {
        try
        {
            return View(new MilkQualityQueueViewModel
            {
                From = from, To = to, UnresolvedOnly = unresolvedOnly,
                Items = await quality.SearchAsync(from, to, null, unresolvedOnly, page, 50, ct)
            });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); return View(new MilkQualityQueueViewModel()); }
    }

    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        try
        {
            var detail = await quality.GetCollectionAsync(id, ct);
            if (detail is null) return NotFound();
            return View(await BuildViewModel(detail, ct));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    public async Task<IActionResult> CreateSample(QualitySampleForm model, CancellationToken ct)
    {
        try
        {
            await quality.CreateSampleAsync(new CreateMilkQualitySampleRequest(model.IdempotencyKey,
                model.MilkCollectionId, model.SampleNumber, model.CollectedAtUtc, model.Notes), ct);
            TempData["Status"] = "Quality sample recorded.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Details), new { id = model.MilkCollectionId });
    }

    [HttpPost]
    public async Task<IActionResult> RecordTest(QualityTestForm model, CancellationToken ct)
    {
        try
        {
            await quality.RecordTestAsync(model.SampleId, new RecordMilkQualityTestRequest(model.IdempotencyKey,
                model.FatPercentage, model.SNFPercentage, model.TemperatureCelsius, model.Density, model.DensityUnit,
                model.Acidity, model.AcidityUnit, model.AcidityMethod, model.AdulterationResult,
                model.AdulterationMethod, model.TestMethod, model.DeviceId, model.TestedAtUtc, model.Notes)
                { AdulterationTestType = model.AdulterationTestType }, ct);
            TempData["Status"] = "Test result recorded as an immutable attempt.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        var detail = await quality.GetCollectionIdForSampleAsync(model.SampleId, ct);
        if (!detail.HasValue) return NotFound();
        return RedirectToAction(nameof(Details), new { id = detail });
    }

    [HttpPost]
    public async Task<IActionResult> RecordAdulterationTest(QualityAdulterationTestForm model, CancellationToken ct)
    {
        try
        {
            await quality.RecordAdulterationTestAsync(model.SampleId, model.TestAttemptId,
                new RecordMilkAdulterationTestRequest(model.IdempotencyKey, model.TestType, model.Result,
                    model.Method, model.TestedAtUtc, model.Notes, model.EvidenceReference), ct);
            TempData["Status"] = "Adulteration assay recorded as an immutable result.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        var collectionId = await quality.GetCollectionIdForSampleAsync(model.SampleId, ct);
        if (!collectionId.HasValue) return NotFound();
        return RedirectToAction(nameof(Details), new { id = collectionId.Value });
    }

    [HttpPost]
    public async Task<IActionResult> RequestRetest(QualityRetestForm model, CancellationToken ct)
    {
        try
        {
            await quality.RequestRetestAsync(model.SampleId, new RequestMilkRetestRequest(model.IdempotencyKey, model.Reason), ct);
            TempData["Status"] = "Retest request sent for approval.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> ReviewRetest(QualityRetestReviewForm model, Guid collectionId, CancellationToken ct)
    {
        try
        {
            await quality.ReviewRetestAsync(model.RequestId,
                new ReviewMilkRetestRequest(model.Approve, model.Reason, model.ExpectedRowVersion), ct);
            TempData["Status"] = model.Approve ? "Retest approved. One additional attempt is authorized." : "Retest request rejected.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Details), new { id = collectionId });
    }

    [HttpPost]
    public async Task<IActionResult> RecordDecision(QualityDecisionForm model, CancellationToken ct)
    {
        try
        {
            var allocations = model.Allocations.Where(x => x.AcceptedQuantityLitres > 0)
                .Select(x => new MilkQualityDecisionAllocationRequest(x.TestAttemptId, x.AcceptedQuantityLitres)).ToArray();
            await quality.RecordDecisionAsync(model.CollectionId, new RecordMilkQualityDecisionRequest(
                model.IdempotencyKey, allocations, model.RejectedQuantityLitres, model.HeldQuantityLitres,
                model.Reason, model.RetestRequestId, model.ExpectedCollectionRowVersion), ct);
            TempData["Status"] = "Quality decision recorded. Original collection readings remain unchanged.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (OperationalOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Details), new { id = model.CollectionId });
    }

    private async Task<MilkQualityDetailsViewModel> BuildViewModel(MilkQualityCollectionDetails detail, CancellationToken ct)
    {
        var owner = User.IsInRole(DairyRoles.Owner);
        var manager = User.IsInRole(DairyRoles.Manager);
        var canRecord = owner || (manager || User.IsInRole(DairyRoles.Collector))
            && await permissions.HasAsync(TenantMilkCollectionPermission.QualityRecordTests, ct);
        var canDecide = owner || manager && await permissions.HasAsync(TenantMilkCollectionPermission.QualityDecide, ct);
        var canApprove = owner || manager && await permissions.HasAsync(TenantMilkCollectionPermission.QualityRetestApprove, ct);
        return new MilkQualityDetailsViewModel
        {
            Detail = detail,
            CanRecordTests = canRecord,
            CanDecide = canDecide,
            CanApproveRetest = canApprove,
            Sample = new QualitySampleForm { MilkCollectionId = detail.CollectionId },
            Decision = new QualityDecisionForm
            {
                CollectionId = detail.CollectionId,
                ExpectedCollectionRowVersion = detail.RowVersion,
                Allocations = detail.Samples.SelectMany(s => s.Attempts)
                    .Select(t => new QualityDecisionAllocationForm { TestAttemptId = t.Id }).ToList()
            }
        };
    }
}
