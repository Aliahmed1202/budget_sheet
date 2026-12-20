using HammerBudget.Application.Analytics;
using HammerBudget.Application.Auth;

namespace HammerBudget.Application.Common.Interfaces;

public interface IAnalyticsService
{
    Task<AuthResult<BoardPortfolioDto>> GetBoardPortfolioAsync(int fiscalYear, CancellationToken cancellationToken = default);
    Task<AuthResult<BoardApprovalsQueueDto>> GetApprovalsQueueAsync(int fiscalYear, CancellationToken cancellationToken = default);
    Task<AuthResult<AnalysisWorkspaceDto>> GetFinancialAnalysisAsync(string countryCode, int fiscalYear, bool inUsd, CancellationToken cancellationToken = default);
}
