using HammerBudget.Domain.Enums;

namespace HammerBudget.Application.Auth;

public sealed record AuthResult<T>(bool Succeeded, T? Data, int StatusCode, string? ErrorMessage = null, IReadOnlyList<string>? ValidationErrors = null)
{
    public static AuthResult<T> Ok(T data) => new(true, data, 200);
    public static AuthResult<T> Fail(int statusCode, string errorMessage, IReadOnlyList<string>? validationErrors = null) =>
        new(false, default, statusCode, errorMessage, validationErrors);
}

public sealed record LoginRequest(string Email, string Password);

public sealed record LoginResponse(
    bool RequiresMfa,
    bool RequiresMfaSetup,
    bool MustChangePassword,
    string? MfaChallengeToken,
    string? AccessToken,
    DateTimeOffset? ExpiresAtUtc,
    CurrentUserDto? User,
    string? RefreshTokenForCookie = null);

public sealed record MfaVerifyRequest(string ChallengeToken, string Code);

public sealed record MfaSetupResponse(string Base32Secret, string OtpAuthUri);

public sealed record MfaConfirmRequest(string Code);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(string Token, string NewPassword);

public sealed record EntraCallbackRequest(string Code, string CodeVerifier);

public sealed record DevQuickLoginRequest(UserRole Role, string? CountryCode = "BJ");

public sealed record CurrentUserDto(
    Guid Id,
    string FullName,
    string Email,
    UserRole Role,
    string? CountryCode,
    bool MfaEnabled,
    bool MfaEnforced,
    bool MustChangePassword,
    IReadOnlyList<string> Permissions);

public sealed record SessionDto(
    Guid Id,
    string? IpAddress,
    string? UserAgent,
    DateTimeOffset IssuedAtUtc,
    DateTimeOffset LastActivityAtUtc,
    DateTimeOffset ExpiresAtUtc,
    bool IsCurrent);

public sealed record AuditIntegrityResult(
    bool IsValid,
    long TotalEventsChecked,
    long? FirstInvalidSequenceNumber,
    string? FailureReason);
