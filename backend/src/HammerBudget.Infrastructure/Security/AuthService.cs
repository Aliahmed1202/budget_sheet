using System.Security.Cryptography;
using System.Text;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Common.Options;
using HammerBudget.Application.Security;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HammerBudget.Infrastructure.Security;

public sealed class AuthService : IAuthService
{
    private const string GenericLoginError = "Invalid email or password.";
    private const string GenericEntraError = "Not authorized to access this application.";

    private readonly IAppDbContext _dbContext;
    private readonly ICurrentUserService _currentUser;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IPasswordPolicyValidator _passwordPolicy;
    private readonly ISecretEncryptionService _encryption;
    private readonly ITotpService _totp;
    private readonly ITokenService _tokenService;
    private readonly IAuditService _audit;
    private readonly IEmailSender _emailSender;
    private readonly IEntraOidcClient _entraClient;
    private readonly JwtOptions _jwtOptions;
    private readonly AuthSecurityOptions _securityOptions;

    public AuthService(
        IAppDbContext dbContext,
        ICurrentUserService currentUser,
        IPasswordHasher passwordHasher,
        IPasswordPolicyValidator passwordPolicy,
        ISecretEncryptionService encryption,
        ITotpService totp,
        ITokenService tokenService,
        IAuditService audit,
        IEmailSender emailSender,
        IEntraOidcClient entraClient,
        IOptions<JwtOptions> jwtOptions,
        IOptions<AuthSecurityOptions> securityOptions)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _passwordHasher = passwordHasher;
        _passwordPolicy = passwordPolicy;
        _encryption = encryption;
        _totp = totp;
        _tokenService = tokenService;
        _audit = audit;
        _emailSender = emailSender;
        _entraClient = entraClient;
        _jwtOptions = jwtOptions.Value;
        _securityOptions = securityOptions.Value;
    }

    public async Task<AuthResult<LoginResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        string normalizedEmail = NormalizeEmail(request.Email);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        User? user = await _dbContext.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        if (user is null || user.AuthProvider != AuthProvider.LOCAL || string.IsNullOrEmpty(user.PasswordHash))
        {
            _passwordHasher.VerifyDummy(request.Password);
            await _audit.WriteAsync(new AuditWriteRequest(
                "Auth",
                normalizedEmail,
                "LOGIN_FAILED",
                "Local login failed (unknown or non-local account)."), cancellationToken);
            return AuthResult<LoginResponse>.Fail(401, GenericLoginError);
        }

        if (user.Status == UserStatus.DEACTIVATED)
        {
            _passwordHasher.VerifyDummy(request.Password);
            await _audit.WriteAsync(new AuditWriteRequest(
                "Auth",
                user.Id.ToString(),
                "LOGIN_FAILED_DEACTIVATED",
                "Login attempted on deactivated account.",
                user.CountryCode,
                ActorIdOverride: user.Id,
                ActorNameOverride: user.FullName,
                ActorRoleOverride: user.Role.ToString()), cancellationToken);
            return AuthResult<LoginResponse>.Fail(401, GenericLoginError);
        }

        if (user.LockoutEndUtc.HasValue && user.LockoutEndUtc.Value > now)
        {
            _passwordHasher.VerifyDummy(request.Password);
            return AuthResult<LoginResponse>.Fail(401, GenericLoginError);
        }

        if (!_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= _securityOptions.MaxFailedLoginAttempts)
            {
                int tier = Math.Min(4, user.FailedLoginCount - _securityOptions.MaxFailedLoginAttempts);
                int lockoutMinutes = _securityOptions.BaseLockoutMinutes * (1 << tier);
                user.LockoutEndUtc = now.AddMinutes(lockoutMinutes);
                user.Status = UserStatus.LOCKED;
                user.UpdatedAtUtc = now;
                await _dbContext.SaveChangesAsync(cancellationToken);

                await _audit.WriteAsync(new AuditWriteRequest(
                    "Auth",
                    user.Id.ToString(),
                    "ACCOUNT_LOCKED",
                    $"Account locked for {lockoutMinutes} minutes after {user.FailedLoginCount} failed login attempts.",
                    user.CountryCode,
                    ActorIdOverride: user.Id,
                    ActorNameOverride: user.FullName,
                    ActorRoleOverride: user.Role.ToString()), cancellationToken);
            }
            else
            {
                user.UpdatedAtUtc = now;
                await _dbContext.SaveChangesAsync(cancellationToken);
                await _audit.WriteAsync(new AuditWriteRequest(
                    "Auth",
                    user.Id.ToString(),
                    "LOGIN_FAILED",
                    "Invalid password.",
                    user.CountryCode,
                    ActorIdOverride: user.Id,
                    ActorNameOverride: user.FullName,
                    ActorRoleOverride: user.Role.ToString()), cancellationToken);
            }

            return AuthResult<LoginResponse>.Fail(401, GenericLoginError);
        }

        // Valid credentials
        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        if (user.Status == UserStatus.LOCKED)
        {
            user.Status = UserStatus.ACTIVE;
        }
        user.UpdatedAtUtc = now;
        await _dbContext.SaveChangesAsync(cancellationToken);

        bool mfaRequired = IsMfaMandatory(user) || user.MfaEnabled;
        if (mfaRequired && user.MfaEnabled && !string.IsNullOrEmpty(user.MfaSecretEncrypted))
        {
            (string challengeToken, _) = _tokenService.CreateMfaChallengeToken(user);
            return AuthResult<LoginResponse>.Ok(new LoginResponse(
                RequiresMfa: true,
                RequiresMfaSetup: false,
                MustChangePassword: user.MustChangePassword,
                MfaChallengeToken: challengeToken,
                AccessToken: null,
                ExpiresAtUtc: null,
                User: null));
        }

        return await IssueSessionTokensAsync(
            user,
            requiresMfaSetup: mfaRequired && !user.MfaEnabled,
            cancellationToken);
    }

    public async Task<AuthResult<LoginResponse>> VerifyMfaAsync(MfaVerifyRequest request, CancellationToken cancellationToken = default)
    {
        Guid? userId = _tokenService.ValidateMfaChallengeToken(request.ChallengeToken);
        if (!userId.HasValue)
        {
            return AuthResult<LoginResponse>.Fail(401, "Invalid or expired MFA challenge.");
        }

        User? user = await _dbContext.Users
            .IgnoreQueryFilters()
            .Include(u => u.RecoveryCodes)
            .FirstOrDefaultAsync(u => u.Id == userId.Value, cancellationToken);

        if (user is null || user.Status != UserStatus.ACTIVE || string.IsNullOrEmpty(user.MfaSecretEncrypted))
        {
            return AuthResult<LoginResponse>.Fail(401, "Invalid or expired MFA challenge.");
        }

        string secret = _encryption.Decrypt(user.MfaSecretEncrypted);
        bool valid = _totp.ValidateCode(secret, request.Code);

        if (!valid)
        {
            string codeHash = _tokenService.HashToken(request.Code.Trim().ToUpperInvariant());
            UserRecoveryCode? recovery = user.RecoveryCodes.FirstOrDefault(r => !r.IsUsed && r.CodeHash == codeHash);
            if (recovery is not null)
            {
                recovery.IsUsed = true;
                recovery.UsedAtUtc = DateTimeOffset.UtcNow;
                valid = true;
            }
        }

        if (!valid)
        {
            await _audit.WriteAsync(new AuditWriteRequest(
                "Auth",
                user.Id.ToString(),
                "MFA_FAILED",
                "Invalid MFA verification code.",
                user.CountryCode,
                ActorIdOverride: user.Id,
                ActorNameOverride: user.FullName,
                ActorRoleOverride: user.Role.ToString()), cancellationToken);
            return AuthResult<LoginResponse>.Fail(401, "Invalid MFA verification code.");
        }

        return await IssueSessionTokensAsync(user, requiresMfaSetup: false, cancellationToken);
    }

    public async Task<AuthResult<MfaSetupResponse>> SetupMfaAsync(CancellationToken cancellationToken = default)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return AuthResult<MfaSetupResponse>.Fail(401, "Unauthorized.");
        }

        User? user = await _dbContext.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == _currentUser.UserId.Value, cancellationToken);

        if (user is null || user.Status != UserStatus.ACTIVE)
        {
            return AuthResult<MfaSetupResponse>.Fail(401, "Unauthorized.");
        }

        string secret = _totp.GenerateSecret();
        user.MfaSecretEncrypted = _encryption.Encrypt(secret);
        user.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        string uri = _totp.BuildOtpAuthUri("HammerGroupBudget", user.Email, secret);
        return AuthResult<MfaSetupResponse>.Ok(new MfaSetupResponse(secret, uri));
    }

    public async Task<AuthResult<LoginResponse>> ConfirmMfaAsync(MfaConfirmRequest request, CancellationToken cancellationToken = default)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return AuthResult<LoginResponse>.Fail(401, "Unauthorized.");
        }

        User? user = await _dbContext.Users
            .IgnoreQueryFilters()
            .Include(u => u.RecoveryCodes)
            .FirstOrDefaultAsync(u => u.Id == _currentUser.UserId.Value, cancellationToken);

        if (user is null || string.IsNullOrEmpty(user.MfaSecretEncrypted))
        {
            return AuthResult<LoginResponse>.Fail(400, "MFA setup has not been initiated.");
        }

        string secret = _encryption.Decrypt(user.MfaSecretEncrypted);
        if (!_totp.ValidateCode(secret, request.Code))
        {
            return AuthResult<LoginResponse>.Fail(400, "Invalid TOTP verification code.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        user.MfaEnabled = true;
        user.UpdatedAtUtc = now;

        foreach (var existing in user.RecoveryCodes)
        {
            _dbContext.UserRecoveryCodes.Remove(existing);
        }

        IReadOnlyList<string> rawRecoveryCodes = _totp.GenerateRecoveryCodes(10);
        foreach (string code in rawRecoveryCodes)
        {
            _dbContext.UserRecoveryCodes.Add(new UserRecoveryCode
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                CodeHash = _tokenService.HashToken(code.ToUpperInvariant()),
                CreatedAtUtc = now
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            "Auth",
            user.Id.ToString(),
            "MFA_ENABLED",
            "User enabled TOTP MFA.",
            user.CountryCode), cancellationToken);

        return await IssueSessionTokensAsync(user, requiresMfaSetup: false, cancellationToken);
    }

    public async Task<AuthResult<LoginResponse>> RefreshAsync(string? rawRefreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return AuthResult<LoginResponse>.Fail(401, "Missing refresh token.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        string tokenHash = _tokenService.HashToken(rawRefreshToken);

        UserSession? session = await _dbContext.UserSessions
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.RefreshTokenHash == tokenHash, cancellationToken);

        if (session is null || session.User is null)
        {
            return AuthResult<LoginResponse>.Fail(401, "Invalid refresh token.");
        }

        // Refresh token reuse detection: revoke the entire token family!
        if (session.RevokedAtUtc.HasValue)
        {
            var familySessions = await _dbContext.UserSessions
                .Where(s => s.TokenFamilyId == session.TokenFamilyId && s.RevokedAtUtc == null)
                .ToListAsync(cancellationToken);

            foreach (var fam in familySessions)
            {
                fam.RevokedAtUtc = now;
                fam.RevokedReason = "ReuseDetected";
                fam.ReuseDetected = true;
            }
            session.ReuseDetected = true;
            await _dbContext.SaveChangesAsync(cancellationToken);

            await _audit.WriteAsync(new AuditWriteRequest(
                "Auth",
                session.UserId.ToString(),
                "TOKEN_REUSE_DETECTED",
                $"Refresh token reuse detected for family {session.TokenFamilyId}. All family sessions revoked.",
                session.User.CountryCode,
                ActorIdOverride: session.User.Id,
                ActorNameOverride: session.User.FullName,
                ActorRoleOverride: session.User.Role.ToString()), cancellationToken);

            return AuthResult<LoginResponse>.Fail(401, "Refresh token reuse detected. Please sign in again.");
        }

        if (session.User.Status != UserStatus.ACTIVE)
        {
            session.RevokedAtUtc = now;
            session.RevokedReason = "UserInactive";
            await _dbContext.SaveChangesAsync(cancellationToken);
            return AuthResult<LoginResponse>.Fail(401, "Account is not active.");
        }

        bool idleExpired = session.LastActivityAtUtc.AddMinutes(_jwtOptions.RefreshTokenIdleMinutes) <= now;
        if (session.ExpiresAtUtc <= now || idleExpired)
        {
            session.RevokedAtUtc = now;
            session.RevokedReason = idleExpired ? "IdleTimeout" : "AbsoluteExpiry";
            await _dbContext.SaveChangesAsync(cancellationToken);
            return AuthResult<LoginResponse>.Fail(401, "Session expired.");
        }

        // Rotate refresh token
        session.RevokedAtUtc = now;
        session.RevokedReason = "Rotated";

        string nextRefreshToken = _tokenService.GenerateOpaqueRefreshToken();
        var nextSession = new UserSession
        {
            Id = Guid.NewGuid(),
            UserId = session.UserId,
            TokenFamilyId = session.TokenFamilyId,
            RefreshTokenHash = _tokenService.HashToken(nextRefreshToken),
            IpAddress = _currentUser.IpAddress,
            UserAgent = _currentUser.UserAgent,
            IssuedAtUtc = now,
            LastActivityAtUtc = now,
            ExpiresAtUtc = session.ExpiresAtUtc
        };
        _dbContext.UserSessions.Add(nextSession);
        await _dbContext.SaveChangesAsync(cancellationToken);

        (string accessToken, DateTimeOffset expiresAt) = _tokenService.CreateAccessToken(session.User, nextSession.Id);

        return AuthResult<LoginResponse>.Ok(new LoginResponse(
            RequiresMfa: false,
            RequiresMfaSetup: IsMfaMandatory(session.User) && !session.User.MfaEnabled,
            MustChangePassword: session.User.MustChangePassword,
            MfaChallengeToken: null,
            AccessToken: accessToken,
            ExpiresAtUtc: expiresAt,
            User: ToCurrentUserDto(session.User),
            RefreshTokenForCookie: nextRefreshToken));
    }

    public async Task LogoutAsync(string? rawRefreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return;
        }

        string hash = _tokenService.HashToken(rawRefreshToken);
        UserSession? session = await _dbContext.UserSessions
            .FirstOrDefaultAsync(s => s.RefreshTokenHash == hash && s.RevokedAtUtc == null, cancellationToken);

        if (session is not null)
        {
            session.RevokedAtUtc = DateTimeOffset.UtcNow;
            session.RevokedReason = "Logout";
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task LogoutAllAsync(CancellationToken cancellationToken = default)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        var sessions = await _dbContext.UserSessions
            .Where(s => s.UserId == _currentUser.UserId.Value && s.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var s in sessions)
        {
            s.RevokedAtUtc = now;
            s.RevokedReason = "LogoutAll";
        }
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            "Auth",
            _currentUser.UserId.Value.ToString(),
            "LOGOUT_ALL_SESSIONS",
            $"Revoked {sessions.Count} active session(s)."), cancellationToken);
    }

    public async Task<IReadOnlyList<SessionDto>> GetActiveSessionsAsync(CancellationToken cancellationToken = default)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return [];
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        Guid? currentSid = _currentUser.SessionId;

        return await _dbContext.UserSessions
            .AsNoTracking()
            .Where(s => s.UserId == _currentUser.UserId.Value && s.RevokedAtUtc == null && s.ExpiresAtUtc > now)
            .OrderByDescending(s => s.LastActivityAtUtc)
            .Select(s => new SessionDto(
                s.Id,
                s.IpAddress,
                s.UserAgent,
                s.IssuedAtUtc,
                s.LastActivityAtUtc,
                s.ExpiresAtUtc,
                currentSid.HasValue && s.Id == currentSid.Value))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> RevokeSessionAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return false;
        }

        UserSession? session = await _dbContext.UserSessions
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == _currentUser.UserId.Value && s.RevokedAtUtc == null, cancellationToken);

        if (session is null)
        {
            return false;
        }

        session.RevokedAtUtc = DateTimeOffset.UtcNow;
        session.RevokedReason = "UserRevoked";
        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<CurrentUserDto?> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return null;
        }

        User? user = await _dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == _currentUser.UserId.Value && u.Status == UserStatus.ACTIVE, cancellationToken);

        return user is null ? null : ToCurrentUserDto(user);
    }

    public async Task<AuthResult<bool>> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken = default)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return AuthResult<bool>.Fail(401, "Unauthorized.");
        }

        User? user = await _dbContext.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == _currentUser.UserId.Value, cancellationToken);

        if (user is null || user.AuthProvider != AuthProvider.LOCAL || string.IsNullOrEmpty(user.PasswordHash))
        {
            return AuthResult<bool>.Fail(400, "Password change is only supported for local accounts.");
        }

        if (!_passwordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
        {
            return AuthResult<bool>.Fail(400, "Current password is incorrect.");
        }

        var (isValid, errors) = await _passwordPolicy.ValidateAsync(request.NewPassword, user.Id, cancellationToken);
        if (!isValid)
        {
            return AuthResult<bool>.Fail(422, "Password does not meet security policy.", errors);
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        string newHash = _passwordHasher.HashPassword(request.NewPassword);
        user.PasswordHash = newHash;
        user.MustChangePassword = false;
        user.UpdatedAtUtc = now;

        _dbContext.UserPasswordHistories.Add(new UserPasswordHistory
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            PasswordHash = newHash,
            CreatedAtUtc = now
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            "Auth",
            user.Id.ToString(),
            "PASSWORD_CHANGED",
            "User changed password.",
            user.CountryCode), cancellationToken);

        return AuthResult<bool>.Ok(true);
    }

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
    {
        string normalized = NormalizeEmail(request.Email);
        User? user = await _dbContext.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalized && u.AuthProvider == AuthProvider.LOCAL && u.Status != UserStatus.DEACTIVATED, cancellationToken);

        if (user is null)
        {
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        string rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        _dbContext.UserActionTokens.Add(new UserActionToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Purpose = ActionTokenPurpose.PASSWORD_RESET,
            TokenHash = _tokenService.HashToken(rawToken),
            ExpiresAtUtc = now.AddHours(24),
            CreatedAtUtc = now,
            CreatedBy = "SELF_SERVICE_RESET"
        });
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _emailSender.SendAsync(
            user.Email,
            "Hammer Group Budget — Password Reset",
            $"Use this one-time token within 24 hours to reset your password: {rawToken}",
            cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            "Auth",
            user.Id.ToString(),
            "PASSWORD_RESET_REQUESTED",
            "Password reset token issued.",
            user.CountryCode,
            ActorIdOverride: user.Id,
            ActorNameOverride: user.FullName,
            ActorRoleOverride: user.Role.ToString()), cancellationToken);
    }

    public async Task<AuthResult<bool>> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string tokenHash = _tokenService.HashToken(request.Token.Trim());

        UserActionToken? actionToken = await _dbContext.UserActionTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash && t.UsedAtUtc == null && t.ExpiresAtUtc > now, cancellationToken);

        if (actionToken?.User is null || actionToken.User.Status == UserStatus.DEACTIVATED)
        {
            return AuthResult<bool>.Fail(400, "Invalid or expired reset token.");
        }

        var (isValid, errors) = await _passwordPolicy.ValidateAsync(request.NewPassword, actionToken.UserId, cancellationToken);
        if (!isValid)
        {
            return AuthResult<bool>.Fail(422, "Password does not meet security policy.", errors);
        }

        User user = actionToken.User;
        string newHash = _passwordHasher.HashPassword(request.NewPassword);

        actionToken.UsedAtUtc = now;
        user.PasswordHash = newHash;
        user.Status = UserStatus.ACTIVE;
        user.MustChangePassword = false;
        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        user.UpdatedAtUtc = now;

        _dbContext.UserPasswordHistories.Add(new UserPasswordHistory
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            PasswordHash = newHash,
            CreatedAtUtc = now
        });

        // Revoke all existing sessions on password reset
        var sessions = await _dbContext.UserSessions
            .Where(s => s.UserId == user.Id && s.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var s in sessions)
        {
            s.RevokedAtUtc = now;
            s.RevokedReason = "PasswordReset";
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            "Auth",
            user.Id.ToString(),
            "PASSWORD_RESET_COMPLETED",
            "Password reset completed via one-time token.",
            user.CountryCode,
            ActorIdOverride: user.Id,
            ActorNameOverride: user.FullName,
            ActorRoleOverride: user.Role.ToString()), cancellationToken);

        return AuthResult<bool>.Ok(true);
    }

    public async Task<AuthResult<LoginResponse>> EntraCallbackAsync(EntraCallbackRequest request, CancellationToken cancellationToken = default)
    {
        EntraIdentity? identity = await _entraClient.ExchangeCodeAsync(request.Code, request.CodeVerifier, cancellationToken);
        if (identity is null)
        {
            return AuthResult<LoginResponse>.Fail(401, GenericEntraError);
        }

        string normalizedEmail = NormalizeEmail(identity.Email);
        User? user = await _dbContext.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u =>
                u.EntraObjectId == identity.ObjectId ||
                u.NormalizedEmail == normalizedEmail,
                cancellationToken);

        // No auto-provisioning: unknown or non-Entra or deactivated users are rejected identically.
        if (user is null || user.AuthProvider != AuthProvider.ENTRA || user.Status != UserStatus.ACTIVE)
        {
            await _audit.WriteAsync(new AuditWriteRequest(
                "Auth",
                normalizedEmail,
                "ENTRA_LOGIN_DENIED",
                "Entra ID identity is not pre-provisioned or active."), cancellationToken);
            return AuthResult<LoginResponse>.Fail(403, GenericEntraError);
        }

        if (string.IsNullOrEmpty(user.EntraObjectId))
        {
            user.EntraObjectId = identity.ObjectId;
            user.UpdatedAtUtc = DateTimeOffset.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return await IssueSessionTokensAsync(user, requiresMfaSetup: false, cancellationToken);
    }

    public async Task<AuthResult<LoginResponse>> DevQuickLoginAsync(DevQuickLoginRequest request, CancellationToken cancellationToken = default)
    {
        bool isScoped = request.Role is UserRole.COUNTRY_MANAGER or UserRole.COUNTRY_FINANCE or UserRole.COUNTRY_HR;
        string? countryCode = isScoped
            ? (string.IsNullOrWhiteSpace(request.CountryCode) ? "BJ" : request.CountryCode.Trim().ToUpperInvariant())
            : null;

        User? user = null;
        if (request.Role == UserRole.COUNTRY_MANAGER && countryCode is not null)
        {
            user = await _dbContext.Users
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(u =>
                    u.Role == UserRole.COUNTRY_MANAGER &&
                    u.CountryCode == countryCode &&
                    u.Status != UserStatus.DEACTIVATED,
                    cancellationToken);
        }

        string normalizedEmail = $"DEV.{request.Role}{(countryCode is null ? string.Empty : "." + countryCode)}@HAMMER.LOCAL";
        user ??= await _dbContext.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (user is null)
        {
            user = new User
            {
                Id = Guid.NewGuid(),
                FullName = $"Dev {request.Role}{(countryCode is null ? string.Empty : $" ({countryCode})")}",
                Email = normalizedEmail.ToLowerInvariant(),
                NormalizedEmail = normalizedEmail,
                Role = request.Role,
                CountryCode = countryCode,
                Status = UserStatus.ACTIVE,
                AuthProvider = AuthProvider.LOCAL,
                MfaEnabled = false,
                MfaEnforced = false,
                MustChangePassword = false,
                CreatedBy = "DEV_QUICK_LOGIN",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            _dbContext.Users.Add(user);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        else if (user.Status != UserStatus.ACTIVE)
        {
            user.Status = UserStatus.ACTIVE;
            user.UpdatedAtUtc = now;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        await _audit.WriteAsync(new AuditWriteRequest(
            "Auth",
            user.Id.ToString(),
            "DEV_QUICK_LOGIN",
            $"Temporary dev quick login as {user.Role} ({user.CountryCode ?? "GLOBAL"}).",
            user.CountryCode,
            ActorIdOverride: user.Id,
            ActorNameOverride: user.FullName,
            ActorRoleOverride: user.Role.ToString()), cancellationToken);

        return await IssueSessionTokensAsync(user, requiresMfaSetup: false, cancellationToken);
    }

    private async Task<AuthResult<LoginResponse>> IssueSessionTokensAsync(
        User user,
        bool requiresMfaSetup,
        CancellationToken cancellationToken)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        user.LastLoginAtUtc = now;
        user.UpdatedAtUtc = now;

        string rawRefresh = _tokenService.GenerateOpaqueRefreshToken();
        var session = new UserSession
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenFamilyId = Guid.NewGuid(),
            RefreshTokenHash = _tokenService.HashToken(rawRefresh),
            IpAddress = _currentUser.IpAddress,
            UserAgent = _currentUser.UserAgent,
            IssuedAtUtc = now,
            LastActivityAtUtc = now,
            ExpiresAtUtc = now.AddHours(_jwtOptions.SessionAbsoluteHours)
        };

        _dbContext.UserSessions.Add(session);
        await _dbContext.SaveChangesAsync(cancellationToken);

        (string accessToken, DateTimeOffset expiresAt) = _tokenService.CreateAccessToken(user, session.Id);

        await _audit.WriteAsync(new AuditWriteRequest(
            "Auth",
            user.Id.ToString(),
            "LOGIN_SUCCEEDED",
            $"User logged in via {user.AuthProvider}.",
            user.CountryCode,
            ActorIdOverride: user.Id,
            ActorNameOverride: user.FullName,
            ActorRoleOverride: user.Role.ToString()), cancellationToken);

        return AuthResult<LoginResponse>.Ok(new LoginResponse(
            RequiresMfa: false,
            RequiresMfaSetup: requiresMfaSetup,
            MustChangePassword: user.MustChangePassword,
            MfaChallengeToken: null,
            AccessToken: accessToken,
            ExpiresAtUtc: expiresAt,
            User: ToCurrentUserDto(user),
            RefreshTokenForCookie: rawRefresh));
    }

    private static bool IsMfaMandatory(User user) =>
        user.AuthProvider == AuthProvider.LOCAL &&
        (user.Role is UserRole.HIGH_BOARD or UserRole.SYSTEM_ADMIN || user.MfaEnforced);

    private static string NormalizeEmail(string email) => email.Trim().ToUpperInvariant();

    private static CurrentUserDto ToCurrentUserDto(User user) =>
        new(
            user.Id,
            user.FullName,
            user.Email,
            user.Role,
            user.CountryCode,
            user.MfaEnabled,
            user.MfaEnforced,
            user.MustChangePassword,
            RolePermissionMap.GetPermissions(user.Role).OrderBy(p => p).ToArray());
}
