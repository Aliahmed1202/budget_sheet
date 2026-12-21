using HammerBudget.Application.Auth;
using HammerBudget.Application.Forecasts;
using HammerBudget.Application.MonthlyClose;

namespace HammerBudget.Application.Common.Interfaces;

public interface IMonthlyCloseService
{
    Task<AuthResult<MonthlyCloseWorkspaceDto>> GetWorkspaceAsync(string countryCode, int fiscalYear, int monthIndex, CancellationToken cancellationToken = default);
    Task<AuthResult<MonthlyCloseWorkspaceDto>> SaveActualsAsync(Guid monthlyCloseId, SaveActualsRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<MonthlyCloseWorkspaceDto>> ImportQuickBooksPnlAsync(Guid monthlyCloseId, Stream fileStream, string fileName, CancellationToken cancellationToken = default);
    Task<AuthResult<(byte[] Bytes, string FileName)>> ExportActualsTemplateAsync(Guid monthlyCloseId, CancellationToken cancellationToken = default);
    Task<AuthResult<MonthlyCloseWorkspaceDto>> RunReconciliationAsync(Guid monthlyCloseId, CancellationToken cancellationToken = default);
    Task<AuthResult<ReconciliationExceptionDto>> ResolveExceptionAsync(Guid exceptionId, ResolveExceptionRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<MonthlyCloseWorkspaceDto>> SubmitCloseAsync(Guid monthlyCloseId, CancellationToken cancellationToken = default);
    Task<AuthResult<MonthlyCloseWorkspaceDto>> ReviewCloseAsync(Guid monthlyCloseId, ReviewDecisionRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<PostCloseAdjustmentDto>> CreatePostCloseAdjustmentAsync(Guid monthlyCloseId, CreatePostCloseAdjustmentRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<PostCloseAdjustmentDto>> ReviewPostCloseAdjustmentAsync(Guid adjustmentId, ReviewDecisionRequest request, CancellationToken cancellationToken = default);
}
