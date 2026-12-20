using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Hr;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HammerBudget.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/hr/{countryCode}/{fiscalYear:int}/staff")]
public sealed class HrStaffController : ControllerBase
{
    private readonly IHrStaffService _hrStaffService;

    public HrStaffController(IHrStaffService hrStaffService)
    {
        _hrStaffService = hrStaffService;
    }

    [HttpGet]
    public async Task<IActionResult> GetStaff(string countryCode, int fiscalYear, CancellationToken cancellationToken)
    {
        AuthResult<HrStaffWorkspaceDto> result = await _hrStaffService.GetStaffWorkspaceAsync(countryCode, fiscalYear, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPut]
    public async Task<IActionResult> SaveStaff(
        string countryCode,
        int fiscalYear,
        [FromBody] SaveHrStaffRequest request,
        CancellationToken cancellationToken)
    {
        AuthResult<HrStaffWorkspaceDto> result = await _hrStaffService.SaveStaffAsync(countryCode, fiscalYear, request, cancellationToken);
        return ToActionResult(result);
    }

    private IActionResult ToActionResult<T>(AuthResult<T> result) =>
        result.Succeeded ? Ok(result.Data) : Problem(result.ErrorMessage, statusCode: result.StatusCode);
}
