using HammerBudget.Application.Auth;
using HammerBudget.Domain.Enums;

namespace HammerBudget.Application.Users;

public sealed record UserListQuery(
    int Page = 1,
    int PageSize = 25,
    string? Search = null,
    UserRole? Role = null,
    string? CountryCode = null,
    UserStatus? Status = null,
    AuthProvider? AuthProvider = null,
    string? SortBy = "createdAt",
    string? SortDir = "desc");

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed record UserSummaryDto(
    Guid Id,
    string FullName,
    string Email,
    UserRole Role,
    string? CountryCode,
    UserStatus Status,
    AuthProvider AuthProvider,
    bool MfaEnabled,
    bool MfaEnforced,
    DateTimeOffset? LastLoginAtUtc,
    DateTimeOffset CreatedAtUtc,
    string RowVersionBase64);

public sealed record UserKpiSummaryDto(
    int Total,
    int Active,
    int Invited,
    int Locked,
    int Deactivated,
    IReadOnlyDictionary<string, int> ByRole,
    IReadOnlyDictionary<string, int> ByCountry,
    IReadOnlyList<string> CountriesMissingManager);

public sealed record CountryStaffingRowDto(
    string CountryCode,
    string CountryName,
    int ManagerCount,
    int FinanceCount,
    int HrCount,
    Guid? ActiveManagerId,
    string? ActiveManagerName);

public sealed record UserAuditItemDto(
    Guid Id,
    DateTimeOffset TimestampUtc,
    string ActorName,
    string? ActorRole,
    string Action,
    string Details);

public sealed record UserDetailDto(
    UserSummaryDto User,
    IReadOnlyList<SessionDto> ActiveSessions,
    IReadOnlyList<UserAuditItemDto> AuditHistory);

public sealed record CreateUserRequest(
    string FullName,
    string Email,
    UserRole Role,
    string? CountryCode,
    AuthProvider AuthProvider,
    bool MfaEnforced);

public sealed record UpdateUserRequest(
    string FullName,
    UserRole Role,
    string? CountryCode,
    bool MfaEnforced,
    string? Reason,
    string RowVersionBase64);

public sealed record UserActionReasonRequest(string Reason);
