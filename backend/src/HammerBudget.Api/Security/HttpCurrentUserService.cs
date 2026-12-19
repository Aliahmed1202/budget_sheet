using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Domain.Enums;

namespace HammerBudget.Api.Security;

public sealed class HttpCurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpCurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private HttpContext? Context => _httpContextAccessor.HttpContext;
    private ClaimsPrincipal? User => Context?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;

    public Guid? UserId
    {
        get
        {
            string? sub = User?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(sub, out Guid id) ? id : null;
        }
    }

    public string? Email =>
        User?.FindFirst(JwtRegisteredClaimNames.Email)?.Value
        ?? User?.FindFirst(ClaimTypes.Email)?.Value;

    public string? FullName => User?.FindFirst("name")?.Value;

    public UserRole? Role
    {
        get
        {
            string? roleStr = User?.FindFirst("role")?.Value
                ?? User?.FindFirst(ClaimTypes.Role)?.Value;
            return Enum.TryParse<UserRole>(roleStr, out UserRole role) ? role : null;
        }
    }

    public string? CountryCode => User?.FindFirst("country")?.Value;

    public Guid? SessionId
    {
        get
        {
            string? sid = User?.FindFirst("sid")?.Value;
            return Guid.TryParse(sid, out Guid id) ? id : null;
        }
    }

    public bool IsGlobalScope => Role is UserRole.HIGH_BOARD or UserRole.SYSTEM_ADMIN;

    public string? IpAddress => Context?.Connection.RemoteIpAddress?.ToString();

    public string? UserAgent => Context?.Request.Headers.UserAgent.ToString();

    public string? CorrelationId => Context?.TraceIdentifier;
}
