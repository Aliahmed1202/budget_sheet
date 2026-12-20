using HammerBudget.Application.Analytics;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HammerBudget.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/analytics")]
public sealed class AnalyticsController : ControllerBase
{
    private readonly IAnalyticsService _analyticsService;

    public AnalyticsController(IAnalyticsService analyticsService)
    {
        _analyticsService = analyticsService;
    }

    [HttpGet("board/portfolio")]
    public async Task<IActionResult> GetBoardPortfolio(
        [FromQuery] int fiscalYear = 2026,
        CancellationToken cancellationToken = default) =>
        ToResult(await _analyticsService.GetBoardPortfolioAsync(fiscalYear, cancellationToken));

    [HttpGet("board/approvals")]
    public async Task<IActionResult> GetBoardApprovals(
        [FromQuery] int fiscalYear = 2026,
        CancellationToken cancellationToken = default) =>
        ToResult(await _analyticsService.GetApprovalsQueueAsync(fiscalYear, cancellationToken));

    [HttpGet("financial")]
    public async Task<IActionResult> GetFinancialAnalysis(
        [FromQuery] string countryCode = "BJ",
        [FromQuery] int fiscalYear = 2026,
        [FromQuery] bool inUsd = false,
        CancellationToken cancellationToken = default) =>
        ToResult(await _analyticsService.GetFinancialAnalysisAsync(countryCode, fiscalYear, inUsd, cancellationToken));

    private IActionResult ToResult<T>(AuthResult<T> result) =>
        result.Succeeded ? Ok(result.Data) : Problem(result.ErrorMessage, statusCode: result.StatusCode);
}
