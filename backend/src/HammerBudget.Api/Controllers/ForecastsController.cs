using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Forecasts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HammerBudget.Api.Controllers;

[ApiController]
[Route("api/v1/forecasts")]
[Authorize]
public class ForecastsController : ControllerBase
{
    private readonly IForecastService _forecastService;

    public ForecastsController(IForecastService forecastService)
    {
        _forecastService = forecastService;
    }

    [HttpGet("{countryCode}/{fiscalYear:int}")]
    public async Task<IActionResult> GetWorkspace(string countryCode, int fiscalYear, CancellationToken cancellationToken) =>
        ToResult(await _forecastService.GetWorkspaceAsync(countryCode, fiscalYear, cancellationToken));

    [HttpGet("finance-access")]
    public async Task<IActionResult> GetFinanceAccessStatus([FromQuery] int fiscalYear = 2026, CancellationToken cancellationToken = default) =>
        ToResult(await _forecastService.GetFinanceAccessStatusAsync(fiscalYear, cancellationToken));

    [HttpGet("assignments")]
    public async Task<IActionResult> ListAssignments([FromQuery] int fiscalYear = 2026, CancellationToken cancellationToken = default) =>
        ToResult(await _forecastService.ListAssignmentsAsync(fiscalYear, cancellationToken));

    [HttpPut("{id:guid}/draft")]
    public async Task<IActionResult> SaveDraft(
        Guid id,
        [FromBody] SaveForecastDraftRequest request,
        CancellationToken cancellationToken) =>
        ToResult(await _forecastService.SaveDraftAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/projects")]
    public async Task<IActionResult> AddProject(
        Guid id,
        [FromBody] AddProjectRequest request,
        CancellationToken cancellationToken) =>
        ToResult(await _forecastService.AddProjectAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/delegate")]
    public async Task<IActionResult> DelegatePreparer(
        Guid id,
        [FromBody] DelegateForecastRequest request,
        CancellationToken cancellationToken) =>
        ToResult(await _forecastService.DelegatePreparerAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/finance-request")]
    public async Task<IActionResult> RequestFinanceDelegation(
        Guid id,
        [FromBody] FinanceDelegationRequestDto request,
        CancellationToken cancellationToken) =>
        ToResult(await _forecastService.RequestFinanceDelegationAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/finance-request/respond")]
    public async Task<IActionResult> RespondFinanceDelegation(
        Guid id,
        [FromBody] RespondDelegationRequest request,
        CancellationToken cancellationToken) =>
        ToResult(await _forecastService.RespondFinanceDelegationAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken cancellationToken) =>
        ToResult(await _forecastService.SubmitForecastAsync(id, cancellationToken));

    [HttpPost("{id:guid}/manager-review")]
    public async Task<IActionResult> ManagerReview(
        Guid id,
        [FromBody] ReviewDecisionRequest request,
        CancellationToken cancellationToken) =>
        ToResult(await _forecastService.ManagerReviewAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/board-review")]
    public async Task<IActionResult> BoardReview(
        Guid id,
        [FromBody] ReviewDecisionRequest request,
        CancellationToken cancellationToken) =>
        ToResult(await _forecastService.BoardReviewAsync(id, request, cancellationToken));

    private IActionResult ToResult<T>(AuthResult<T> result) =>
        result.Succeeded ? Ok(result.Data) : Problem(result.ErrorMessage, statusCode: result.StatusCode);
}
