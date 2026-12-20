using HammerBudget.Application.Auth;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using Microsoft.IdentityModel.Tokens;

namespace HammerBudget.Application.Common.Interfaces;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Email { get; }
    string? FullName { get; }
    UserRole? Role { get; }
    string? CountryCode { get; }
    Guid? SessionId { get; }
    bool IsAuthenticated { get; }
    bool IsGlobalScope { get; }
    string? IpAddress { get; }
    string? UserAgent { get; }
    string? CorrelationId { get; }
}

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string encodedHash);
    void VerifyDummy(string password);
}

public interface IPasswordPolicyValidator
{
    Task<(bool IsValid, IReadOnlyList<string> Errors)> ValidateAsync(
        string password,
        Guid? userId,
        CancellationToken cancellationToken = default);
}

public interface ISecretEncryptionService
{
    string Encrypt(string plaintext);
    string Decrypt(string ciphertext);
}

public interface ITotpService
{
    string GenerateSecret();
    string BuildOtpAuthUri(string issuer, string email, string base32Secret);
    bool ValidateCode(string base32Secret, string code, DateTimeOffset? utcNow = null);
    IReadOnlyList<string> GenerateRecoveryCodes(int count = 10);
}

public interface ITokenService
{
    (string Token, DateTimeOffset ExpiresAtUtc) CreateAccessToken(User user, Guid sessionId);
    (string Token, DateTimeOffset ExpiresAtUtc) CreateMfaChallengeToken(User user);
    Guid? ValidateMfaChallengeToken(string challengeToken);
    string GenerateOpaqueRefreshToken();
    string HashToken(string rawToken);
    TokenValidationParameters GetValidationParameters();
}

public sealed record AuditWriteRequest(
    string EntityType,
    string EntityId,
    string Action,
    string Details,
    string? CountryCode = null,
    string? BeforeJson = null,
    string? AfterJson = null,
    Guid? ActorIdOverride = null,
    string? ActorNameOverride = null,
    string? ActorRoleOverride = null);

public interface IAuditService
{
    Task WriteAsync(AuditWriteRequest request, CancellationToken cancellationToken = default);
    Task<AuditIntegrityResult> VerifyIntegrityAsync(CancellationToken cancellationToken = default);
}

public interface IEmailSender
{
    Task SendAsync(string toEmail, string subject, string textBody, CancellationToken cancellationToken = default);
}

public sealed record EntraIdentity(string ObjectId, string Email, string Name);

public interface IEntraOidcClient
{
    string BuildAuthorizeUrl(string state, string codeChallenge);
    Task<EntraIdentity?> ExchangeCodeAsync(string code, string codeVerifier, CancellationToken cancellationToken = default);
}

public interface IAuthService
{
    Task<AuthResult<LoginResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<LoginResponse>> VerifyMfaAsync(MfaVerifyRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<MfaSetupResponse>> SetupMfaAsync(CancellationToken cancellationToken = default);
    Task<AuthResult<LoginResponse>> ConfirmMfaAsync(MfaConfirmRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<LoginResponse>> RefreshAsync(string? rawRefreshToken, CancellationToken cancellationToken = default);
    Task LogoutAsync(string? rawRefreshToken, CancellationToken cancellationToken = default);
    Task LogoutAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SessionDto>> GetActiveSessionsAsync(CancellationToken cancellationToken = default);
    Task<bool> RevokeSessionAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task<CurrentUserDto?> GetCurrentUserAsync(CancellationToken cancellationToken = default);
    Task<AuthResult<bool>> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken = default);
    Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<bool>> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<LoginResponse>> EntraCallbackAsync(EntraCallbackRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<LoginResponse>> DevQuickLoginAsync(DevQuickLoginRequest request, CancellationToken cancellationToken = default);
}
