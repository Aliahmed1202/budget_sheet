using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Forecasts;
using HammerBudget.Application.MonthlyClose;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HammerBudget.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/monthly-close")]
public sealed class MonthlyCloseController : ControllerBase
{
    private readonly IMonthlyCloseService _monthlyCloseService;

    public MonthlyCloseController(IMonthlyCloseService monthlyCloseService)
    {
        _monthlyCloseService = monthlyCloseService;
    }

    [HttpGet("{countryCode}/{fiscalYear:int}/{monthIndex:int}")]
    public async Task<IActionResult> GetWorkspace(
        string countryCode,
        int fiscalYear,
        int monthIndex,
        CancellationToken cancellationToken) =>
        ToResult(await _monthlyCloseService.GetWorkspaceAsync(countryCode, fiscalYear, monthIndex, cancellationToken));

    [HttpPut("{id:guid}/actuals")]
    public async Task<IActionResult> SaveActuals(
        Guid id,
        [FromBody] SaveActualsRequest request,
        CancellationToken cancellationToken) =>
        ToResult(await _monthlyCloseService.SaveActualsAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/reconcile")]
    public async Task<IActionResult> RunReconciliation(Guid id, CancellationToken cancellationToken) =>
        ToResult(await _monthlyCloseService.RunReconciliationAsync(id, cancellationToken));

    [HttpPost("exceptions/{exceptionId:guid}/resolve")]
    public async Task<IActionResult> ResolveException(
        Guid exceptionId,
        [FromBody] ResolveExceptionRequest request,
        CancellationToken cancellationToken) =>
        ToResult(await _monthlyCloseService.ResolveExceptionAsync(exceptionId, request, cancellationToken));

    [HttpPost("{id:guid}/submit")]
    public async Task<IActionResult> SubmitClose(Guid id, CancellationToken cancellationToken) =>
        ToResult(await _monthlyCloseService.SubmitCloseAsync(id, cancellationToken));

    [HttpPost("{id:guid}/review")]
    public async Task<IActionResult> ReviewClose(
        Guid id,
        [FromBody] ReviewDecisionRequest request,
        CancellationToken cancellationToken) =>
        ToResult(await _monthlyCloseService.ReviewCloseAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/adjustments")]
    public async Task<IActionResult> CreateAdjustment(
        Guid id,
        [FromBody] CreatePostCloseAdjustmentRequest request,
        CancellationToken cancellationToken) =>
        ToResult(await _monthlyCloseService.CreatePostCloseAdjustmentAsync(id, request, cancellationToken));

    [HttpPost("adjustments/{adjustmentId:guid}/review")]
    public async Task<IActionResult> ReviewAdjustment(
        Guid adjustmentId,
        [FromBody] ReviewDecisionRequest request,
        CancellationToken cancellationToken) =>
        ToResult(await _monthlyCloseService.ReviewPostCloseAdjustmentAsync(adjustmentId, request, cancellationToken));

    private IActionResult ToResult<T>(AuthResult<T> result) =>
        result.Succeeded ? Ok(result.Data) : Problem(result.ErrorMessage, statusCode: result.StatusCode);
}
