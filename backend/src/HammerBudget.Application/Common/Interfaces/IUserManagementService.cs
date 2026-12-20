using HammerBudget.Application.Auth;
using HammerBudget.Application.Users;

namespace HammerBudget.Application.Common.Interfaces;

public interface IUserManagementService
{
    Task<AuthResult<PagedResult<UserSummaryDto>>> GetUsersAsync(UserListQuery query, CancellationToken cancellationToken = default);
    Task<AuthResult<UserKpiSummaryDto>> GetKpisAsync(CancellationToken cancellationToken = default);
    Task<AuthResult<IReadOnlyList<CountryStaffingRowDto>>> GetCountryMatrixAsync(CancellationToken cancellationToken = default);
    Task<AuthResult<UserDetailDto>> GetUserDetailAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<AuthResult<UserSummaryDto>> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<UserSummaryDto>> UpdateUserAsync(Guid userId, UpdateUserRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<bool>> ResendInviteAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<AuthResult<bool>> ForcePasswordResetAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<AuthResult<bool>> UnlockUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<AuthResult<bool>> ResetMfaAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<AuthResult<bool>> RevokeAllSessionsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<AuthResult<UserSummaryDto>> DeactivateUserAsync(Guid userId, UserActionReasonRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<UserSummaryDto>> ReactivateUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<AuthResult<byte[]>> ExportCsvAsync(UserListQuery query, CancellationToken cancellationToken = default);
}
