using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Users;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.Infrastructure.Users;

public sealed class UserManagementService : IUserManagementService
{
    private readonly IAppDbContext _dbContext;
    private readonly ICurrentUserService _currentUser;
    private readonly ITokenService _tokenService;
    private readonly IEmailSender _emailSender;
    private readonly IAuditService _audit;

    public UserManagementService(
        IAppDbContext dbContext,
        ICurrentUserService currentUser,
        ITokenService tokenService,
        IEmailSender emailSender,
        IAuditService audit)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _tokenService = tokenService;
        _emailSender = emailSender;
        _audit = audit;
    }

    private bool IsAdmin => _currentUser.Role == UserRole.SYSTEM_ADMIN;
    private bool IsManager => _currentUser.Role == UserRole.COUNTRY_MANAGER;
    private bool CanManageUsers => IsAdmin || IsManager;

    public async Task<AuthResult<PagedResult<UserSummaryDto>>> GetUsersAsync(
        UserListQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!CanManageUsers)
        {
            return AuthResult<PagedResult<UserSummaryDto>>.Fail(403, "Forbidden.");
        }

        int page = Math.Max(1, query.Page);
        int pageSize = Math.Clamp(query.PageSize, 1, 100);

        IQueryable<User> q = BuildScopedQuery(query);
        int totalCount = await q.CountAsync(cancellationToken);

        bool desc = string.Equals(query.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
        q = (query.SortBy?.ToLowerInvariant()) switch
        {
            "fullname" => desc ? q.OrderByDescending(u => u.FullName) : q.OrderBy(u => u.FullName),
            "email" => desc ? q.OrderByDescending(u => u.Email) : q.OrderBy(u => u.Email),
            "role" => desc ? q.OrderByDescending(u => u.Role) : q.OrderBy(u => u.Role),
            "countrycode" => desc ? q.OrderByDescending(u => u.CountryCode) : q.OrderBy(u => u.CountryCode),
            "status" => desc ? q.OrderByDescending(u => u.Status) : q.OrderBy(u => u.Status),
            "lastlogin" => desc ? q.OrderByDescending(u => u.LastLoginAtUtc) : q.OrderBy(u => u.LastLoginAtUtc),
            _ => desc ? q.OrderByDescending(u => u.CreatedAtUtc) : q.OrderBy(u => u.CreatedAtUtc)
        };

        List<User> entities = await q
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return AuthResult<PagedResult<UserSummaryDto>>.Ok(
            new PagedResult<UserSummaryDto>(entities.Select(ToSummaryDto).ToList(), totalCount, page, pageSize));
    }

    public async Task<AuthResult<UserKpiSummaryDto>> GetKpisAsync(CancellationToken cancellationToken = default)
    {
        if (!CanManageUsers)
        {
            return AuthResult<UserKpiSummaryDto>.Fail(403, "Forbidden.");
        }

        List<User> users = await BuildScopedQuery(new UserListQuery(PageSize: 100)).ToListAsync(cancellationToken);

        var byRole = users
            .GroupBy(u => u.Role.ToString())
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        var byCountry = users
            .Where(u => !string.IsNullOrWhiteSpace(u.CountryCode))
            .GroupBy(u => u.CountryCode!)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        IReadOnlyList<string> missingManager = [];
        if (IsAdmin)
        {
            List<string> allCountryCodes = await _dbContext.Countries
                .AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.CountryCode)
                .Select(c => c.CountryCode)
                .ToListAsync(cancellationToken);

            HashSet<string> countriesWithManager = users
                .Where(u => u.Role == UserRole.COUNTRY_MANAGER && u.Status != UserStatus.DEACTIVATED && u.CountryCode != null)
                .Select(u => u.CountryCode!)
                .ToHashSet(StringComparer.Ordinal);

            missingManager = allCountryCodes.Where(c => !countriesWithManager.Contains(c)).ToList();
        }

        return AuthResult<UserKpiSummaryDto>.Ok(new UserKpiSummaryDto(
            Total: users.Count,
            Active: users.Count(u => u.Status == UserStatus.ACTIVE),
            Invited: users.Count(u => u.Status == UserStatus.INVITED),
            Locked: users.Count(u => u.Status == UserStatus.LOCKED),
            Deactivated: users.Count(u => u.Status == UserStatus.DEACTIVATED),
            ByRole: byRole,
            ByCountry: byCountry,
            CountriesMissingManager: missingManager));
    }

    public async Task<AuthResult<IReadOnlyList<CountryStaffingRowDto>>> GetCountryMatrixAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAdmin)
        {
            return AuthResult<IReadOnlyList<CountryStaffingRowDto>>.Fail(403, "Only System Administrators can view the global country staffing matrix.");
        }

        List<Country> countries = await _dbContext.Countries
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken);

        List<User> activeUsers = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Status != UserStatus.DEACTIVATED && u.CountryCode != null)
            .ToListAsync(cancellationToken);

        var rows = countries.Select(c =>
        {
            var scoped = activeUsers.Where(u => u.CountryCode == c.CountryCode).ToList();
            User? manager = scoped.FirstOrDefault(u => u.Role == UserRole.COUNTRY_MANAGER);
            return new CountryStaffingRowDto(
                c.CountryCode,
                c.Name,
                scoped.Count(u => u.Role == UserRole.COUNTRY_MANAGER),
                scoped.Count(u => u.Role == UserRole.COUNTRY_FINANCE),
                scoped.Count(u => u.Role == UserRole.COUNTRY_HR),
                manager?.Id,
                manager?.FullName);
        }).ToList();

        return AuthResult<IReadOnlyList<CountryStaffingRowDto>>.Ok(rows);
    }

    public async Task<AuthResult<UserDetailDto>> GetUserDetailAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (!CanManageUsers)
        {
            return AuthResult<UserDetailDto>.Fail(403, "Forbidden.");
        }

        User? user = await _dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
        {
            return AuthResult<UserDetailDto>.Fail(404, "User not found.");
        }

        if (!IsTargetInActorScope(user.Role, user.CountryCode))
        {
            return AuthResult<UserDetailDto>.Fail(403, "You do not have permission to view this user.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<SessionDto> sessions = await _dbContext.UserSessions
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.RevokedAtUtc == null && s.ExpiresAtUtc > now)
            .OrderByDescending(s => s.LastActivityAtUtc)
            .Select(s => new SessionDto(s.Id, s.IpAddress, s.UserAgent, s.IssuedAtUtc, s.LastActivityAtUtc, s.ExpiresAtUtc, false))
            .ToListAsync(cancellationToken);

        string idStr = userId.ToString();
        List<UserAuditItemDto> auditHistory = await _dbContext.AuditEvents
            .AsNoTracking()
            .Where(a => a.EntityId == idStr || a.ActorId == userId)
            .OrderByDescending(a => a.TimestampUtc)
            .Take(50)
            .Select(a => new UserAuditItemDto(a.Id, a.TimestampUtc, a.ActorName, a.ActorRole, a.Action, a.Details))
            .ToListAsync(cancellationToken);

        return AuthResult<UserDetailDto>.Ok(new UserDetailDto(ToSummaryDto(user), sessions, auditHistory));
    }

    public async Task<AuthResult<UserSummaryDto>> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        if (!CanManageUsers)
        {
            return AuthResult<UserSummaryDto>.Fail(403, "Forbidden.");
        }

        string? normalizedCountry = string.IsNullOrWhiteSpace(request.CountryCode)
            ? null
            : request.CountryCode.Trim().ToUpperInvariant();

        if (IsManager)
        {
            if (request.Role is not (UserRole.COUNTRY_FINANCE or UserRole.COUNTRY_HR))
            {
                return AuthResult<UserSummaryDto>.Fail(403, "Country Managers can only create Country Finance or Country HR users.");
            }

            if (!string.Equals(normalizedCountry, _currentUser.CountryCode, StringComparison.OrdinalIgnoreCase))
            {
                return AuthResult<UserSummaryDto>.Fail(403, "Country Managers can only create users in their own assigned country.");
            }
        }

        if (normalizedCountry is not null)
        {
            bool countryExists = await _dbContext.Countries.AnyAsync(c => c.CountryCode == normalizedCountry && c.IsActive, cancellationToken);
            if (!countryExists)
            {
                return AuthResult<UserSummaryDto>.Fail(422, $"Unknown or inactive country '{normalizedCountry}'.");
            }
        }

        string normalizedEmail = request.Email.Trim().ToUpperInvariant();
        bool emailExists = await _dbContext.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
        if (emailExists)
        {
            return AuthResult<UserSummaryDto>.Fail(409, "A user with this email address already exists.");
        }

        if (request.Role == UserRole.COUNTRY_MANAGER && normalizedCountry is not null)
        {
            bool managerExists = await _dbContext.Users.AnyAsync(
                u => u.CountryCode == normalizedCountry && u.Role == UserRole.COUNTRY_MANAGER && u.Status != UserStatus.DEACTIVATED,
                cancellationToken);
            if (managerExists)
            {
                return AuthResult<UserSummaryDto>.Fail(409, $"Country {normalizedCountry} already has an active Country Manager.");
            }
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        bool mfaEnforced = request.MfaEnforced || request.Role is UserRole.HIGH_BOARD or UserRole.SYSTEM_ADMIN;
        UserStatus initialStatus = request.AuthProvider == AuthProvider.ENTRA ? UserStatus.ACTIVE : UserStatus.INVITED;

        var user = new User
        {
            Id = Guid.NewGuid(),
            FullName = request.FullName.Trim(),
            Email = request.Email.Trim(),
            NormalizedEmail = normalizedEmail,
            Role = request.Role,
            CountryCode = normalizedCountry,
            Status = initialStatus,
            AuthProvider = request.AuthProvider,
            MfaEnabled = false,
            MfaEnforced = mfaEnforced,
            MustChangePassword = request.AuthProvider == AuthProvider.LOCAL,
            CreatedBy = _currentUser.Email ?? "SYSTEM",
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            Source = DataSourceChannel.MANUAL,
            SourceRef = "USER_MANAGEMENT_UI",
            ImportedBy = _currentUser.Email,
            ImportedAtUtc = now
        };

        _dbContext.Users.Add(user);

        if (request.AuthProvider == AuthProvider.LOCAL)
        {
            await IssueActionTokenAndSendEmailAsync(user, ActionTokenPurpose.INVITE, cancellationToken);
        }

        if (user.Role is UserRole.COUNTRY_FINANCE or UserRole.COUNTRY_HR && user.CountryCode is not null)
        {
            _dbContext.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                TargetRole = UserRole.COUNTRY_MANAGER,
                CountryCode = user.CountryCode,
                Severity = NotificationSeverity.INFO,
                Title = "New country user provisioned",
                Message = $"{user.FullName} ({user.Role}) was created in {user.CountryCode} by {_currentUser.FullName ?? _currentUser.Email}.",
                LinkUrl = "/users",
                CreatedAtUtc = now
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            "User",
            user.Id.ToString(),
            "USER_CREATED",
            $"Created user {user.Email} with role {user.Role} ({user.CountryCode ?? "GLOBAL"}).",
            user.CountryCode,
            AfterJson: SerializeSafeUserSnapshot(user)), cancellationToken);

        return AuthResult<UserSummaryDto>.Ok(ToSummaryDto(user));
    }

    public async Task<AuthResult<UserSummaryDto>> UpdateUserAsync(
        Guid userId,
        UpdateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!CanManageUsers)
        {
            return AuthResult<UserSummaryDto>.Fail(403, "Forbidden.");
        }

        User? user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return AuthResult<UserSummaryDto>.Fail(404, "User not found.");
        }

        if (!IsTargetInActorScope(user.Role, user.CountryCode))
        {
            return AuthResult<UserSummaryDto>.Fail(403, "You do not have permission to edit this user.");
        }

        string? nextCountry = string.IsNullOrWhiteSpace(request.CountryCode)
            ? null
            : request.CountryCode.Trim().ToUpperInvariant();

        if (IsManager)
        {
            if (request.Role != user.Role || !string.Equals(nextCountry, user.CountryCode, StringComparison.OrdinalIgnoreCase))
            {
                return AuthResult<UserSummaryDto>.Fail(403, "Country Managers cannot change a user's role or country.");
            }
        }

        bool roleOrCountryChanged = request.Role != user.Role || !string.Equals(nextCountry, user.CountryCode, StringComparison.OrdinalIgnoreCase);
        if (roleOrCountryChanged && string.IsNullOrWhiteSpace(request.Reason))
        {
            return AuthResult<UserSummaryDto>.Fail(422, "A reason is required when changing a user's role or country.");
        }

        if (_currentUser.UserId == user.Id && request.Role != user.Role)
        {
            return AuthResult<UserSummaryDto>.Fail(409, "Administrators cannot demote or change their own role.");
        }

        if (user.Role == UserRole.SYSTEM_ADMIN && request.Role != UserRole.SYSTEM_ADMIN && user.Status != UserStatus.DEACTIVATED)
        {
            int activeAdmins = await _dbContext.Users.CountAsync(
                u => u.Role == UserRole.SYSTEM_ADMIN && u.Status != UserStatus.DEACTIVATED,
                cancellationToken);
            if (activeAdmins <= 1)
            {
                return AuthResult<UserSummaryDto>.Fail(409, "Cannot change role of the last active System Administrator.");
            }
        }

        if (request.Role == UserRole.COUNTRY_MANAGER &&
            nextCountry is not null &&
            user.Status != UserStatus.DEACTIVATED &&
            (user.Role != UserRole.COUNTRY_MANAGER || !string.Equals(user.CountryCode, nextCountry, StringComparison.OrdinalIgnoreCase)))
        {
            bool managerExists = await _dbContext.Users.AnyAsync(
                u => u.Id != user.Id && u.CountryCode == nextCountry && u.Role == UserRole.COUNTRY_MANAGER && u.Status != UserStatus.DEACTIVATED,
                cancellationToken);
            if (managerExists)
            {
                return AuthResult<UserSummaryDto>.Fail(409, $"Country {nextCountry} already has an active Country Manager.");
            }
        }

        byte[] expectedRowVersion;
        try
        {
            expectedRowVersion = Convert.FromBase64String(request.RowVersionBase64);
        }
        catch (FormatException)
        {
            return AuthResult<UserSummaryDto>.Fail(400, "Invalid RowVersion token.");
        }

        if (!user.RowVersion.SequenceEqual(expectedRowVersion))
        {
            return AuthResult<UserSummaryDto>.Fail(409, "This user was modified by another session. Reload and try again.");
        }

        string beforeJson = SerializeSafeUserSnapshot(user);

        user.FullName = request.FullName.Trim();
        user.Role = request.Role;
        user.CountryCode = nextCountry;
        user.MfaEnforced = request.MfaEnforced || request.Role is UserRole.HIGH_BOARD or UserRole.SYSTEM_ADMIN;
        user.UpdatedAtUtc = DateTimeOffset.UtcNow;

        if (roleOrCountryChanged)
        {
            _dbContext.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                TargetRole = UserRole.SYSTEM_ADMIN,
                Severity = NotificationSeverity.WARNING,
                Title = "User role or country changed",
                Message = $"{user.Email} updated to {user.Role} ({user.CountryCode ?? "GLOBAL"}). Reason: {request.Reason}",
                LinkUrl = "/users",
                CreatedAtUtc = DateTimeOffset.UtcNow
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            "User",
            user.Id.ToString(),
            "USER_UPDATED",
            $"Updated user {user.Email}.{(roleOrCountryChanged ? $" Reason: {request.Reason}" : string.Empty)}",
            user.CountryCode,
            BeforeJson: beforeJson,
            AfterJson: SerializeSafeUserSnapshot(user)), cancellationToken);

        return AuthResult<UserSummaryDto>.Ok(ToSummaryDto(user));
    }

    public async Task<AuthResult<bool>> ResendInviteAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var (user, err) = await LoadScopedUserAsync(userId, cancellationToken);
        if (err is not null)
        {
            return AuthResult<bool>.Fail(err.Value.Status, err.Value.Message);
        }

        if (user!.AuthProvider != AuthProvider.LOCAL || user.Status != UserStatus.INVITED)
        {
            return AuthResult<bool>.Fail(409, "Invites can only be resent to invited local users.");
        }

        await IssueActionTokenAndSendEmailAsync(user, ActionTokenPurpose.INVITE, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest("User", user.Id.ToString(), "USER_INVITE_RESENT", $"Resent invite to {user.Email}.", user.CountryCode), cancellationToken);
        return AuthResult<bool>.Ok(true);
    }

    public async Task<AuthResult<bool>> ForcePasswordResetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var (user, err) = await LoadScopedUserAsync(userId, cancellationToken);
        if (err is not null)
        {
            return AuthResult<bool>.Fail(err.Value.Status, err.Value.Message);
        }

        if (user!.AuthProvider != AuthProvider.LOCAL)
        {
            return AuthResult<bool>.Fail(409, "Password reset is only supported for local accounts.");
        }

        user.MustChangePassword = true;
        user.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await IssueActionTokenAndSendEmailAsync(user, ActionTokenPurpose.PASSWORD_RESET, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest("User", user.Id.ToString(), "USER_PASSWORD_RESET_FORCED", $"Forced password reset for {user.Email}.", user.CountryCode), cancellationToken);
        return AuthResult<bool>.Ok(true);
    }

    public async Task<AuthResult<bool>> UnlockUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var (user, err) = await LoadScopedUserAsync(userId, cancellationToken);
        if (err is not null)
        {
            return AuthResult<bool>.Fail(err.Value.Status, err.Value.Message);
        }

        user!.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        if (user.Status == UserStatus.LOCKED)
        {
            user.Status = UserStatus.ACTIVE;
        }
        user.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest("User", user.Id.ToString(), "USER_UNLOCKED", $"Unlocked user {user.Email}.", user.CountryCode), cancellationToken);
        return AuthResult<bool>.Ok(true);
    }

    public async Task<AuthResult<bool>> ResetMfaAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var (user, err) = await LoadScopedUserAsync(userId, cancellationToken);
        if (err is not null)
        {
            return AuthResult<bool>.Fail(err.Value.Status, err.Value.Message);
        }

        user!.MfaEnabled = false;
        user.MfaSecretEncrypted = null;
        user.UpdatedAtUtc = DateTimeOffset.UtcNow;

        List<UserRecoveryCode> codes = await _dbContext.UserRecoveryCodes.Where(r => r.UserId == user.Id).ToListAsync(cancellationToken);
        foreach (var c in codes)
        {
            _dbContext.UserRecoveryCodes.Remove(c);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(new AuditWriteRequest("User", user.Id.ToString(), "USER_MFA_RESET", $"Reset MFA for {user.Email}.", user.CountryCode), cancellationToken);
        return AuthResult<bool>.Ok(true);
    }

    public async Task<AuthResult<bool>> RevokeAllSessionsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var (user, err) = await LoadScopedUserAsync(userId, cancellationToken);
        if (err is not null)
        {
            return AuthResult<bool>.Fail(err.Value.Status, err.Value.Message);
        }

        int revoked = await RevokeUserSessionsInternalAsync(user!.Id, "AdminRevoked", cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest("User", user.Id.ToString(), "USER_SESSIONS_REVOKED", $"Revoked {revoked} session(s) for {user.Email}.", user.CountryCode), cancellationToken);
        return AuthResult<bool>.Ok(true);
    }

    public async Task<AuthResult<UserSummaryDto>> DeactivateUserAsync(
        Guid userId,
        UserActionReasonRequest request,
        CancellationToken cancellationToken = default)
    {
        var (user, err) = await LoadScopedUserAsync(userId, cancellationToken);
        if (err is not null)
        {
            return AuthResult<UserSummaryDto>.Fail(err.Value.Status, err.Value.Message);
        }

        if (_currentUser.UserId == user!.Id)
        {
            return AuthResult<UserSummaryDto>.Fail(409, "You cannot deactivate your own account.");
        }

        if (user.Role == UserRole.SYSTEM_ADMIN && user.Status != UserStatus.DEACTIVATED)
        {
            int activeAdmins = await _dbContext.Users.CountAsync(
                u => u.Role == UserRole.SYSTEM_ADMIN && u.Status != UserStatus.DEACTIVATED,
                cancellationToken);
            if (activeAdmins <= 1)
            {
                return AuthResult<UserSummaryDto>.Fail(409, "Cannot deactivate the last active System Administrator.");
            }
        }

        string beforeJson = SerializeSafeUserSnapshot(user);
        user.Status = UserStatus.DEACTIVATED;
        user.UpdatedAtUtc = DateTimeOffset.UtcNow;

        int revoked = await RevokeUserSessionsInternalAsync(user.Id, "UserDeactivated", cancellationToken);

        if (user.Role is UserRole.COUNTRY_FINANCE or UserRole.COUNTRY_HR && user.CountryCode is not null)
        {
            _dbContext.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                TargetRole = UserRole.COUNTRY_MANAGER,
                CountryCode = user.CountryCode,
                Severity = NotificationSeverity.WARNING,
                Title = "Country user deactivated",
                Message = $"{user.FullName} ({user.Role}) in {user.CountryCode} was deactivated. Reason: {request.Reason}",
                LinkUrl = "/users",
                CreatedAtUtc = DateTimeOffset.UtcNow
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            "User",
            user.Id.ToString(),
            "USER_DEACTIVATED",
            $"Deactivated {user.Email} and revoked {revoked} session(s). Reason: {request.Reason}",
            user.CountryCode,
            BeforeJson: beforeJson,
            AfterJson: SerializeSafeUserSnapshot(user)), cancellationToken);

        return AuthResult<UserSummaryDto>.Ok(ToSummaryDto(user));
    }

    public async Task<AuthResult<UserSummaryDto>> ReactivateUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var (user, err) = await LoadScopedUserAsync(userId, cancellationToken);
        if (err is not null)
        {
            return AuthResult<UserSummaryDto>.Fail(err.Value.Status, err.Value.Message);
        }

        if (user!.Role == UserRole.COUNTRY_MANAGER && user.CountryCode is not null)
        {
            bool managerExists = await _dbContext.Users.AnyAsync(
                u => u.Id != user.Id && u.CountryCode == user.CountryCode && u.Role == UserRole.COUNTRY_MANAGER && u.Status != UserStatus.DEACTIVATED,
                cancellationToken);
            if (managerExists)
            {
                return AuthResult<UserSummaryDto>.Fail(409, $"Country {user.CountryCode} already has an active Country Manager.");
            }
        }

        string beforeJson = SerializeSafeUserSnapshot(user);
        user.Status = UserStatus.ACTIVE;
        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        user.UpdatedAtUtc = DateTimeOffset.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            "User",
            user.Id.ToString(),
            "USER_REACTIVATED",
            $"Reactivated user {user.Email}.",
            user.CountryCode,
            BeforeJson: beforeJson,
            AfterJson: SerializeSafeUserSnapshot(user)), cancellationToken);

        return AuthResult<UserSummaryDto>.Ok(ToSummaryDto(user));
    }

    public async Task<AuthResult<byte[]>> ExportCsvAsync(UserListQuery query, CancellationToken cancellationToken = default)
    {
        if (!CanManageUsers)
        {
            return AuthResult<byte[]>.Fail(403, "Forbidden.");
        }

        List<User> users = await BuildScopedQuery(query)
            .OrderBy(u => u.FullName)
            .ToListAsync(cancellationToken);

        var sb = new StringBuilder();
        sb.AppendLine("Id,FullName,Email,Role,CountryCode,Status,AuthProvider,MfaEnabled,MfaEnforced,LastLoginAtUtc,CreatedAtUtc");
        foreach (User u in users)
        {
            sb.AppendLine(string.Join(",",
                EscapeCsv(u.Id.ToString()),
                EscapeCsv(u.FullName),
                EscapeCsv(u.Email),
                EscapeCsv(u.Role.ToString()),
                EscapeCsv(u.CountryCode ?? "GLOBAL"),
                EscapeCsv(u.Status.ToString()),
                EscapeCsv(u.AuthProvider.ToString()),
                u.MfaEnabled ? "true" : "false",
                u.MfaEnforced ? "true" : "false",
                EscapeCsv(u.LastLoginAtUtc?.ToString("O") ?? string.Empty),
                EscapeCsv(u.CreatedAtUtc.ToString("O"))));
        }

        await _audit.WriteAsync(new AuditWriteRequest(
            "User",
            "EXPORT",
            "USERS_EXPORTED_CSV",
            $"Exported {users.Count} user record(s) to CSV.",
            _currentUser.CountryCode), cancellationToken);

        return AuthResult<byte[]>.Ok(Encoding.UTF8.GetBytes(sb.ToString()));
    }

    private IQueryable<User> BuildScopedQuery(UserListQuery query)
    {
        IQueryable<User> q = _dbContext.Users.AsNoTracking();

        if (IsManager)
        {
            string? managerCountry = _currentUser.CountryCode;
            q = q.Where(u => u.CountryCode == managerCountry && (u.Role == UserRole.COUNTRY_FINANCE || u.Role == UserRole.COUNTRY_HR));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            string term = query.Search.Trim().ToUpperInvariant();
            q = q.Where(u => u.NormalizedEmail.Contains(term) || u.FullName.ToUpper().Contains(term));
        }

        if (query.Role.HasValue)
        {
            q = q.Where(u => u.Role == query.Role.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.CountryCode) && IsAdmin)
        {
            string cc = query.CountryCode.Trim().ToUpperInvariant();
            q = q.Where(u => u.CountryCode == cc);
        }

        if (query.Status.HasValue)
        {
            q = q.Where(u => u.Status == query.Status.Value);
        }

        if (query.AuthProvider.HasValue)
        {
            q = q.Where(u => u.AuthProvider == query.AuthProvider.Value);
        }

        return q;
    }

    private bool IsTargetInActorScope(UserRole targetRole, string? targetCountryCode)
    {
        if (IsAdmin)
        {
            return true;
        }

        if (IsManager)
        {
            return targetRole is UserRole.COUNTRY_FINANCE or UserRole.COUNTRY_HR &&
                string.Equals(targetCountryCode, _currentUser.CountryCode, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    private async Task<(User? User, (int Status, string Message)? Error)> LoadScopedUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (!CanManageUsers)
        {
            return (null, (403, "Forbidden."));
        }

        User? user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return (null, (404, "User not found."));
        }

        if (!IsTargetInActorScope(user.Role, user.CountryCode))
        {
            return (null, (403, "You do not have permission to manage this user."));
        }

        return (user, null);
    }

    private async Task<int> RevokeUserSessionsInternalAsync(Guid userId, string reason, CancellationToken cancellationToken)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<UserSession> activeSessions = await _dbContext.UserSessions
            .Where(s => s.UserId == userId && s.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var s in activeSessions)
        {
            s.RevokedAtUtc = now;
            s.RevokedReason = reason;
        }

        return activeSessions.Count;
    }

    private async Task IssueActionTokenAndSendEmailAsync(User user, ActionTokenPurpose purpose, CancellationToken cancellationToken)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        _dbContext.UserActionTokens.Add(new UserActionToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Purpose = purpose,
            TokenHash = _tokenService.HashToken(rawToken),
            ExpiresAtUtc = now.AddHours(24),
            CreatedAtUtc = now,
            CreatedBy = _currentUser.Email ?? "SYSTEM"
        });

        string subject = purpose == ActionTokenPurpose.INVITE
            ? "Hammer Group Budget — Account Invitation"
            : "Hammer Group Budget — Password Reset Required";

        await _emailSender.SendAsync(
            user.Email,
            subject,
            $"Hello {user.FullName},\n\nUse this single-use token within 24 hours to set your password: {rawToken}\n",
            cancellationToken);
    }

    private static UserSummaryDto ToSummaryDto(User u) =>
        new(
            u.Id,
            u.FullName,
            u.Email,
            u.Role,
            u.CountryCode,
            u.Status,
            u.AuthProvider,
            u.MfaEnabled,
            u.MfaEnforced,
            u.LastLoginAtUtc,
            u.CreatedAtUtc,
            Convert.ToBase64String(u.RowVersion));

    private static string SerializeSafeUserSnapshot(User u) =>
        JsonSerializer.Serialize(new
        {
            u.Id,
            u.FullName,
            u.Email,
            Role = u.Role.ToString(),
            u.CountryCode,
            Status = u.Status.ToString(),
            AuthProvider = u.AuthProvider.ToString(),
            u.MfaEnabled,
            u.MfaEnforced
        });

    private static string EscapeCsv(string value)
    {
        // Neutralize CSV/Excel formula injection
        string sanitized = value;
        if (sanitized.Length > 0 && sanitized[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            sanitized = "'" + sanitized;
        }

        string escaped = sanitized.Replace("\"", "\"\"", StringComparison.Ordinal);
        return $"\"{escaped}\"";
    }
}
