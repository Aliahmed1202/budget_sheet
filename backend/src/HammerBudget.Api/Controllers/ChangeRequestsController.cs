using HammerBudget.Application.Auth;
using HammerBudget.Application.ChangeRequests;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Forecasts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HammerBudget.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/change-requests")]
public sealed class ChangeRequestsController : ControllerBase
{
    private readonly IChangeRequestService _changeRequestService;

    public ChangeRequestsController(IChangeRequestService changeRequestService)
    {
        _changeRequestService = changeRequestService;
    }

    [HttpGet]
    public async Task<IActionResult> GetChangeRequests(
        [FromQuery] string? countryCode,
        [FromQuery] int? fiscalYear,
        CancellationToken cancellationToken)
    {
        AuthResult<IReadOnlyList<ChangeRequestDto>> result =
            await _changeRequestService.GetChangeRequestsAsync(countryCode, fiscalYear, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPost]
    public async Task<IActionResult> CreateChangeRequest(
        [FromBody] CreateChangeRequestDto request,
        CancellationToken cancellationToken)
    {
        AuthResult<ChangeRequestDto> result = await _changeRequestService.CreateChangeRequestAsync(request, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPost("{id:guid}/review")]
    public async Task<IActionResult> ReviewChangeRequest(
        Guid id,
        [FromBody] ReviewDecisionRequest request,
        CancellationToken cancellationToken)
    {
        AuthResult<ChangeRequestDto> result = await _changeRequestService.ReviewChangeRequestAsync(id, request, cancellationToken);
        return ToActionResult(result);
    }

    [HttpGet("forecast/{forecastId:guid}/versions")]
    public async Task<IActionResult> GetForecastVersions(Guid forecastId, CancellationToken cancellationToken)
    {
        AuthResult<IReadOnlyList<ForecastVersionDto>> result =
            await _changeRequestService.GetForecastVersionsAsync(forecastId, cancellationToken);
        return ToActionResult(result);
    }

    private IActionResult ToActionResult<T>(AuthResult<T> result) =>
        result.Succeeded ? Ok(result.Data) : Problem(result.ErrorMessage, statusCode: result.StatusCode);
}
