using HammerBudget.Application.Auth;
using HammerBudget.Application.Forecasts;

namespace HammerBudget.Application.Common.Interfaces;

public interface IForecastService
{
    Task<AuthResult<ForecastWorkspaceDto>> GetWorkspaceAsync(string countryCode, int fiscalYear, CancellationToken cancellationToken = default);
    Task<AuthResult<ForecastWorkspaceDto>> SaveDraftAsync(Guid forecastId, SaveForecastDraftRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<ForecastWorkspaceDto>> AddProjectAsync(Guid forecastId, AddProjectRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<ForecastWorkspaceDto>> DelegatePreparerAsync(Guid forecastId, DelegateForecastRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<ForecastWorkspaceDto>> RequestFinanceDelegationAsync(Guid forecastId, FinanceDelegationRequestDto request, CancellationToken cancellationToken = default);
    Task<AuthResult<ForecastWorkspaceDto>> RespondFinanceDelegationAsync(Guid forecastId, RespondDelegationRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<ForecastWorkspaceDto>> SubmitForecastAsync(Guid forecastId, CancellationToken cancellationToken = default);
    Task<AuthResult<ForecastWorkspaceDto>> ManagerReviewAsync(Guid forecastId, ReviewDecisionRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<ForecastWorkspaceDto>> BoardReviewAsync(Guid forecastId, ReviewDecisionRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<FinanceForecastAccessDto>> GetFinanceAccessStatusAsync(int fiscalYear, CancellationToken cancellationToken = default);
    Task<AuthResult<IReadOnlyList<ForecastAssignmentRowDto>>> ListAssignmentsAsync(int fiscalYear, CancellationToken cancellationToken = default);
}
