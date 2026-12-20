using HammerBudget.Application.Auth;
using HammerBudget.Application.ChangeRequests;
using HammerBudget.Application.Forecasts;
using HammerBudget.Application.Hr;

namespace HammerBudget.Application.Common.Interfaces;

public interface IHrStaffService
{
    Task<AuthResult<HrStaffWorkspaceDto>> GetStaffWorkspaceAsync(string countryCode, int fiscalYear, CancellationToken cancellationToken = default);
    Task<AuthResult<HrStaffWorkspaceDto>> SaveStaffAsync(string countryCode, int fiscalYear, SaveHrStaffRequest request, CancellationToken cancellationToken = default);
}

public interface IChangeRequestService
{
    Task<AuthResult<IReadOnlyList<ChangeRequestDto>>> GetChangeRequestsAsync(string? countryCode, int? fiscalYear, CancellationToken cancellationToken = default);
    Task<AuthResult<ChangeRequestDto>> CreateChangeRequestAsync(CreateChangeRequestDto request, CancellationToken cancellationToken = default);
    Task<AuthResult<ChangeRequestDto>> ReviewChangeRequestAsync(Guid changeRequestId, ReviewDecisionRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<IReadOnlyList<ForecastVersionDto>>> GetForecastVersionsAsync(Guid forecastId, CancellationToken cancellationToken = default);
}
