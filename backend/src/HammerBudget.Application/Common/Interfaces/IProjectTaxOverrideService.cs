using HammerBudget.Application.Auth;
using HammerBudget.Application.Forecasts;
using HammerBudget.Application.ProjectTax;
using HammerBudget.Domain.Enums;

namespace HammerBudget.Application.Common.Interfaces;

public interface IProjectTaxOverrideService
{
    Task<AuthResult<IReadOnlyList<ProjectTaxOverrideDto>>> GetRequestsAsync(
        string? countryCode,
        Guid? projectId,
        ChangeRequestStatus? status,
        CancellationToken cancellationToken = default);

    Task<AuthResult<ProjectTaxOverrideDto>> CreateRequestAsync(
        CreateProjectTaxOverrideRequest request,
        CancellationToken cancellationToken = default);

    Task<AuthResult<ProjectTaxOverrideDto>> ReviewRequestAsync(
        Guid requestId,
        ReviewDecisionRequest request,
        CancellationToken cancellationToken = default);
}
