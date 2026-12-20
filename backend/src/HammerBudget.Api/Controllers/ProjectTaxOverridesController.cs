using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Forecasts;
using HammerBudget.Application.ProjectTax;
using HammerBudget.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HammerBudget.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/project-tax-overrides")]
public sealed class ProjectTaxOverridesController : ControllerBase
{
    private readonly IProjectTaxOverrideService _service;

    public ProjectTaxOverridesController(IProjectTaxOverrideService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetRequests(
        [FromQuery] string? countryCode,
        [FromQuery] Guid? projectId,
        [FromQuery] ChangeRequestStatus? status,
        CancellationToken cancellationToken) =>
        ToResult(await _service.GetRequestsAsync(countryCode, projectId, status, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> CreateRequest(
        [FromBody] CreateProjectTaxOverrideRequest request,
        CancellationToken cancellationToken) =>
        ToResult(await _service.CreateRequestAsync(request, cancellationToken));

    [HttpPost("{id:guid}/review")]
    public async Task<IActionResult> ReviewRequest(
        Guid id,
        [FromBody] ReviewDecisionRequest request,
        CancellationToken cancellationToken) =>
        ToResult(await _service.ReviewRequestAsync(id, request, cancellationToken));

    private IActionResult ToResult<T>(AuthResult<T> result) =>
        result.Succeeded ? Ok(result.Data) : Problem(result.ErrorMessage, statusCode: result.StatusCode);
}
