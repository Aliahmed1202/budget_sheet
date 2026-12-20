using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Common.Options;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace HammerBudget.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    public const string RefreshCookieName = "hb_refresh_token";

    private readonly IAuthService _authService;
    private readonly IEntraOidcClient _entraClient;
    private readonly AuthSecurityOptions _securityOptions;
    private readonly JwtOptions _jwtOptions;
    private readonly IHostEnvironment _env;

    public AuthController(
        IAuthService authService,
        IEntraOidcClient entraClient,
        IOptions<AuthSecurityOptions> securityOptions,
        IOptions<JwtOptions> jwtOptions,
        IHostEnvironment env)
    {
        _authService = authService;
        _entraClient = entraClient;
        _securityOptions = securityOptions.Value;
        _jwtOptions = jwtOptions.Value;
        _env = env;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        [FromServices] IValidator<LoginRequest> validator,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        AuthResult<LoginResponse> result = await _authService.LoginAsync(request, cancellationToken);
        return ToAuthActionResult(result);
    }

    [HttpPost("mfa/verify")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> VerifyMfa(
        [FromBody] MfaVerifyRequest request,
        [FromServices] IValidator<MfaVerifyRequest> validator,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        AuthResult<LoginResponse> result = await _authService.VerifyMfaAsync(request, cancellationToken);
        return ToAuthActionResult(result);
    }

    [HttpPost("mfa/setup")]
    [Authorize]
    public async Task<IActionResult> SetupMfa(CancellationToken cancellationToken)
    {
        AuthResult<MfaSetupResponse> result = await _authService.SetupMfaAsync(cancellationToken);
        if (!result.Succeeded)
        {
            return Problem(result.ErrorMessage, statusCode: result.StatusCode);
        }

        return Ok(result.Data);
    }

    [HttpPost("mfa/confirm")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ConfirmMfa(
        [FromBody] MfaConfirmRequest request,
        [FromServices] IValidator<MfaConfirmRequest> validator,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        AuthResult<LoginResponse> result = await _authService.ConfirmMfaAsync(request, cancellationToken);
        return ToAuthActionResult(result);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        if (!HasValidCsrfHeader())
        {
            return Problem("Missing or invalid CSRF protection header.", statusCode: StatusCodes.Status403Forbidden);
        }

        Request.Cookies.TryGetValue(RefreshCookieName, out string? rawRefresh);
        AuthResult<LoginResponse> result = await _authService.RefreshAsync(rawRefresh, cancellationToken);
        return ToAuthActionResult(result);
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (!HasValidCsrfHeader())
        {
            return Problem("Missing or invalid CSRF protection header.", statusCode: StatusCodes.Status403Forbidden);
        }

        Request.Cookies.TryGetValue(RefreshCookieName, out string? rawRefresh);
        await _authService.LogoutAsync(rawRefresh, cancellationToken);
        Response.Cookies.Delete(RefreshCookieName, BuildCookieOptions(DateTimeOffset.UtcNow.AddDays(-1)));
        return NoContent();
    }

    [HttpPost("logout-all")]
    [Authorize]
    public async Task<IActionResult> LogoutAll(CancellationToken cancellationToken)
    {
        await _authService.LogoutAllAsync(cancellationToken);
        Response.Cookies.Delete(RefreshCookieName, BuildCookieOptions(DateTimeOffset.UtcNow.AddDays(-1)));
        return NoContent();
    }

    [HttpGet("sessions")]
    [Authorize]
    public async Task<IActionResult> GetSessions(CancellationToken cancellationToken)
    {
        return Ok(await _authService.GetActiveSessionsAsync(cancellationToken));
    }

    [HttpDelete("sessions/{sessionId:guid}")]
    [Authorize]
    public async Task<IActionResult> RevokeSession(Guid sessionId, CancellationToken cancellationToken)
    {
        bool revoked = await _authService.RevokeSessionAsync(sessionId, cancellationToken);
        return revoked ? NoContent() : NotFound();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        CurrentUserDto? user = await _authService.GetCurrentUserAsync(cancellationToken);
        return user is null ? Unauthorized() : Ok(user);
    }

    [HttpPost("password/change")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        [FromServices] IValidator<ChangePasswordRequest> validator,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        AuthResult<bool> result = await _authService.ChangePasswordAsync(request, cancellationToken);
        if (!result.Succeeded)
        {
            if (result.ValidationErrors is { Count: > 0 })
            {
                return UnprocessableEntity(new ProblemDetails
                {
                    Status = 422,
                    Title = result.ErrorMessage,
                    Extensions = { ["errors"] = result.ValidationErrors }
                });
            }
            return Problem(result.ErrorMessage, statusCode: result.StatusCode);
        }

        return NoContent();
    }

    [HttpPost("password/forgot")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequest request,
        [FromServices] IValidator<ForgotPasswordRequest> validator,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        await _authService.ForgotPasswordAsync(request, cancellationToken);
        return Ok(new { message = "If the account exists, a password reset link has been sent." });
    }

    [HttpPost("password/reset")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequest request,
        [FromServices] IValidator<ResetPasswordRequest> validator,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        AuthResult<bool> result = await _authService.ResetPasswordAsync(request, cancellationToken);
        if (!result.Succeeded)
        {
            if (result.ValidationErrors is { Count: > 0 })
            {
                return UnprocessableEntity(new ProblemDetails
                {
                    Status = 422,
                    Title = result.ErrorMessage,
                    Extensions = { ["errors"] = result.ValidationErrors }
                });
            }
            return Problem(result.ErrorMessage, statusCode: result.StatusCode);
        }

        return NoContent();
    }

    [HttpGet("entra/login")]
    [AllowAnonymous]
    public IActionResult EntraLogin([FromQuery] string state, [FromQuery] string codeChallenge)
    {
        if (string.IsNullOrWhiteSpace(state) || string.IsNullOrWhiteSpace(codeChallenge))
        {
            return BadRequest("state and codeChallenge are required.");
        }

        string url = _entraClient.BuildAuthorizeUrl(state, codeChallenge);
        return Ok(new { authorizeUrl = url });
    }

    [HttpPost("entra/callback")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> EntraCallback(
        [FromBody] EntraCallbackRequest request,
        [FromServices] IValidator<EntraCallbackRequest> validator,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        AuthResult<LoginResponse> result = await _authService.EntraCallbackAsync(request, cancellationToken);
        return ToAuthActionResult(result);
    }

    [HttpPost("dev-quick-login")]
    [AllowAnonymous]
    public async Task<IActionResult> DevQuickLogin(
        [FromBody] DevQuickLoginRequest request,
        CancellationToken cancellationToken)
    {
        if (!_env.IsDevelopment() || !_securityOptions.EnableDevQuickLogin)
        {
            return NotFound();
        }

        AuthResult<LoginResponse> result = await _authService.DevQuickLoginAsync(request, cancellationToken);
        return ToAuthActionResult(result);
    }

    private IActionResult ToAuthActionResult(AuthResult<LoginResponse> result)
    {
        if (!result.Succeeded || result.Data is null)
        {
            return Problem(result.ErrorMessage, statusCode: result.StatusCode);
        }

        if (!string.IsNullOrEmpty(result.Data.RefreshTokenForCookie))
        {
            Response.Cookies.Append(
                RefreshCookieName,
                result.Data.RefreshTokenForCookie,
                BuildCookieOptions(DateTimeOffset.UtcNow.AddHours(_jwtOptions.SessionAbsoluteHours)));
        }

        return Ok(result.Data with { RefreshTokenForCookie = null });
    }

    private CookieOptions BuildCookieOptions(DateTimeOffset expires) =>
        new()
        {
            HttpOnly = true,
            Secure = _securityOptions.RequireHttpsCookie && Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/api/v1/auth",
            Expires = expires
        };

    private bool HasValidCsrfHeader()
    {
        if (!Request.Headers.TryGetValue(_securityOptions.CsrfHeaderName, out var values))
        {
            return false;
        }

        string actual = values.ToString();
        string expected = _securityOptions.CsrfHeaderValue;
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(actual),
            Encoding.UTF8.GetBytes(expected));
    }
}
