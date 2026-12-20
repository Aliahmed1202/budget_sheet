using FluentValidation;
using HammerBudget.Api.Security;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Security;
using HammerBudget.Application.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HammerBudget.Api.Controllers;

[ApiController]
[Route("api/v1/users")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly IUserManagementService _userService;

    public UsersController(IUserManagementService userService)
    {
        _userService = userService;
    }

    [HttpGet]
    public async Task<IActionResult> GetUsers([FromQuery] UserListQuery query, CancellationToken cancellationToken)
    {
        return ToResult(await _userService.GetUsersAsync(query, cancellationToken));
    }

    [HttpGet("kpis")]
    public async Task<IActionResult> GetKpis(CancellationToken cancellationToken)
    {
        return ToResult(await _userService.GetKpisAsync(cancellationToken));
    }

    [HttpGet("country-matrix")]
    [Authorize(Policy = PermissionPolicyProvider.PolicyPrefix + Permissions.UsersManageAll)]
    public async Task<IActionResult> GetCountryMatrix(CancellationToken cancellationToken)
    {
        return ToResult(await _userService.GetCountryMatrixAsync(cancellationToken));
    }

    [HttpGet("export.csv")]
    public async Task<IActionResult> ExportCsv([FromQuery] UserListQuery query, CancellationToken cancellationToken)
    {
        AuthResult<byte[]> result = await _userService.ExportCsvAsync(query, cancellationToken);
        if (!result.Succeeded || result.Data is null)
        {
            return Problem(result.ErrorMessage, statusCode: result.StatusCode);
        }

        return File(result.Data, "text/csv; charset=utf-8", $"hammer-users-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetUserDetail(Guid id, CancellationToken cancellationToken)
    {
        return ToResult(await _userService.GetUserDetailAsync(id, cancellationToken));
    }

    [HttpPost]
    public async Task<IActionResult> CreateUser(
        [FromBody] CreateUserRequest request,
        [FromServices] IValidator<CreateUserRequest> validator,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        AuthResult<UserSummaryDto> result = await _userService.CreateUserAsync(request, cancellationToken);
        if (!result.Succeeded || result.Data is null)
        {
            return Problem(result.ErrorMessage, statusCode: result.StatusCode);
        }

        return CreatedAtAction(nameof(GetUserDetail), new { id = result.Data.Id }, result.Data);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateUser(
        Guid id,
        [FromBody] UpdateUserRequest request,
        [FromServices] IValidator<UpdateUserRequest> validator,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        return ToResult(await _userService.UpdateUserAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/resend-invite")]
    public async Task<IActionResult> ResendInvite(Guid id, CancellationToken cancellationToken) =>
        ToNoContent(await _userService.ResendInviteAsync(id, cancellationToken));

    [HttpPost("{id:guid}/force-password-reset")]
    public async Task<IActionResult> ForcePasswordReset(Guid id, CancellationToken cancellationToken) =>
        ToNoContent(await _userService.ForcePasswordResetAsync(id, cancellationToken));

    [HttpPost("{id:guid}/unlock")]
    public async Task<IActionResult> Unlock(Guid id, CancellationToken cancellationToken) =>
        ToNoContent(await _userService.UnlockUserAsync(id, cancellationToken));

    [HttpPost("{id:guid}/reset-mfa")]
    public async Task<IActionResult> ResetMfa(Guid id, CancellationToken cancellationToken) =>
        ToNoContent(await _userService.ResetMfaAsync(id, cancellationToken));

    [HttpPost("{id:guid}/revoke-sessions")]
    public async Task<IActionResult> RevokeSessions(Guid id, CancellationToken cancellationToken) =>
        ToNoContent(await _userService.RevokeAllSessionsAsync(id, cancellationToken));

    [HttpPost("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(
        Guid id,
        [FromBody] UserActionReasonRequest request,
        [FromServices] IValidator<UserActionReasonRequest> validator,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        return ToResult(await _userService.DeactivateUserAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/reactivate")]
    public async Task<IActionResult> Reactivate(Guid id, CancellationToken cancellationToken) =>
        ToResult(await _userService.ReactivateUserAsync(id, cancellationToken));

    private IActionResult ToResult<T>(AuthResult<T> result) =>
        result.Succeeded
            ? Ok(result.Data)
            : Problem(result.ErrorMessage, statusCode: result.StatusCode);

    private IActionResult ToNoContent(AuthResult<bool> result) =>
        result.Succeeded
            ? NoContent()
            : Problem(result.ErrorMessage, statusCode: result.StatusCode);
}
