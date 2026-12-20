using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Forecasts;
using HammerBudget.Application.ProjectTax;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.Infrastructure.ProjectTax;

public sealed class ProjectTaxOverrideService : IProjectTaxOverrideService
{
    private readonly AppDbContext _dbContext;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    public ProjectTaxOverrideService(
        AppDbContext dbContext,
        ICurrentUserService currentUser,
        IAuditService audit)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _audit = audit;
    }

    public async Task<AuthResult<IReadOnlyList<ProjectTaxOverrideDto>>> GetRequestsAsync(
        string? countryCode,
        Guid? projectId,
        ChangeRequestStatus? status,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role == UserRole.COUNTRY_HR)
        {
            return AuthResult<IReadOnlyList<ProjectTaxOverrideDto>>.Fail(403, "Country HR cannot access project tax override requests.");
        }

        IQueryable<ProjectTaxOverrideRequest> query = _dbContext.ProjectTaxOverrideRequests
            .AsNoTracking()
            .Include(x => x.Project);

        if (!string.IsNullOrWhiteSpace(countryCode))
        {
            string cc = countryCode.Trim().ToUpperInvariant();
            if (!IsCountryAllowed(cc))
            {
                return AuthResult<IReadOnlyList<ProjectTaxOverrideDto>>.Fail(403, $"Forbidden: cannot access requests for '{cc}'.");
            }
            query = query.Where(x => x.CountryCode == cc);
        }

        if (projectId.HasValue)
        {
            query = query.Where(x => x.ProjectId == projectId.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(x => x.Status == status.Value);
        }

        List<ProjectTaxOverrideRequest> items = await query
            .OrderByDescending(x => x.SubmittedAtUtc)
            .ToListAsync(cancellationToken);

        return AuthResult<IReadOnlyList<ProjectTaxOverrideDto>>.Ok(items.Select(MapDto).ToList());
    }

    public async Task<AuthResult<ProjectTaxOverrideDto>> CreateRequestAsync(
        CreateProjectTaxOverrideRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role is not (UserRole.COUNTRY_MANAGER or UserRole.COUNTRY_FINANCE))
        {
            return AuthResult<ProjectTaxOverrideDto>.Fail(403, "Only Country Manager or Country Finance can request a project VAT/WHT override.");
        }

        Project? project = await _dbContext.Projects
            .FirstOrDefaultAsync(p => p.Id == request.ProjectId, cancellationToken);

        if (project is null)
        {
            return AuthResult<ProjectTaxOverrideDto>.Fail(404, "Project not found.");
        }

        if (!IsCountryAllowed(project.CountryCode))
        {
            return AuthResult<ProjectTaxOverrideDto>.Fail(403, $"Forbidden: cannot request override for '{project.CountryCode}'.");
        }

        if (!request.RequestedVatRate.HasValue && !request.RequestedWhtRate.HasValue)
        {
            return AuthResult<ProjectTaxOverrideDto>.Fail(422, "Specify at least one of RequestedVatRate or RequestedWhtRate.");
        }

        if (request.RequestedVatRate is < 0m or > 1m)
        {
            return AuthResult<ProjectTaxOverrideDto>.Fail(422, "RequestedVatRate must be between 0 and 1.");
        }

        if (request.RequestedWhtRate is < 0m or > 1m)
        {
            return AuthResult<ProjectTaxOverrideDto>.Fail(422, "RequestedWhtRate must be between 0 and 1.");
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return AuthResult<ProjectTaxOverrideDto>.Fail(422, "A written justification is required.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        ProjectTaxOverrideRequest entity = new()
        {
            Id = Guid.NewGuid(),
            ProjectId = project.Id,
            CountryCode = project.CountryCode,
            RequestedVatRate = request.RequestedVatRate,
            RequestedWhtRate = request.RequestedWhtRate,
            Reason = request.Reason.Trim(),
            Status = ChangeRequestStatus.PENDING,
            SubmittedBy = _currentUser.Email ?? "system",
            SubmittedAtUtc = now,
            Project = project
        };

        _dbContext.ProjectTaxOverrideRequests.Add(entity);

        _dbContext.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            TargetRole = UserRole.HIGH_BOARD,
            CountryCode = project.CountryCode,
            Severity = NotificationSeverity.WARNING,
            Title = "Project VAT/WHT Override Requested",
            Message = $"{_currentUser.FullName} requested VAT/WHT override on {project.Code}: {entity.Reason}",
            LinkUrl = "/board/approvals",
            CreatedAtUtc = now
        });
        _dbContext.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            TargetRole = UserRole.SYSTEM_ADMIN,
            CountryCode = project.CountryCode,
            Severity = NotificationSeverity.WARNING,
            Title = "Project VAT/WHT Override Requested",
            Message = $"{_currentUser.FullName} requested VAT/WHT override on {project.Code}: {entity.Reason}",
            LinkUrl = "/admin",
            CreatedAtUtc = now
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            EntityType: "ProjectTaxOverrideRequest",
            EntityId: entity.Id.ToString(),
            Action: "PROJECT_TAX_OVERRIDE_REQUESTED",
            Details: $"Requested on {project.Code}: VAT={request.RequestedVatRate}, WHT={request.RequestedWhtRate} ({entity.Reason})",
            CountryCode: project.CountryCode), cancellationToken);

        return AuthResult<ProjectTaxOverrideDto>.Ok(MapDto(entity));
    }

    public async Task<AuthResult<ProjectTaxOverrideDto>> ReviewRequestAsync(
        Guid requestId,
        ReviewDecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role is not (UserRole.HIGH_BOARD or UserRole.SYSTEM_ADMIN))
        {
            return AuthResult<ProjectTaxOverrideDto>.Fail(403, "Only High Board or System Admin can approve or return project VAT/WHT overrides.");
        }

        ProjectTaxOverrideRequest? entity = await _dbContext.ProjectTaxOverrideRequests
            .Include(x => x.Project)
            .FirstOrDefaultAsync(x => x.Id == requestId, cancellationToken);

        if (entity is null || entity.Project is null)
        {
            return AuthResult<ProjectTaxOverrideDto>.Fail(404, "Project tax override request not found.");
        }

        if (entity.Status != ChangeRequestStatus.PENDING)
        {
            return AuthResult<ProjectTaxOverrideDto>.Fail(422, $"Request is already {entity.Status}.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (!request.Approve)
        {
            if (string.IsNullOrWhiteSpace(request.Comments))
            {
                return AuthResult<ProjectTaxOverrideDto>.Fail(422, "Comments are required when returning a project tax override request (BR-04).");
            }
            entity.Status = ChangeRequestStatus.RETURNED;
            entity.ReviewComments = request.Comments.Trim();
        }
        else
        {
            if (entity.RequestedVatRate.HasValue)
            {
                entity.Project.VatRateOverride = entity.RequestedVatRate.Value;
            }
            if (entity.RequestedWhtRate.HasValue)
            {
                entity.Project.WhtRateOverride = entity.RequestedWhtRate.Value;
            }
            entity.Status = ChangeRequestStatus.APPROVED;
            entity.ReviewComments = string.IsNullOrWhiteSpace(request.Comments)
                ? $"Approved by {_currentUser.Role}."
                : request.Comments.Trim();
        }

        entity.ReviewedBy = _currentUser.Email ?? "system";
        entity.ReviewedAtUtc = now;

        _dbContext.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            TargetRole = UserRole.COUNTRY_MANAGER,
            CountryCode = entity.CountryCode,
            Severity = request.Approve ? NotificationSeverity.INFO : NotificationSeverity.WARNING,
            Title = request.Approve ? "Project VAT/WHT Override Approved" : "Project VAT/WHT Override Returned",
            Message = $"Project {entity.Project.Code} VAT/WHT override was {(request.Approve ? "approved" : "returned")}: {entity.ReviewComments}",
            LinkUrl = "/manager/forecast",
            CreatedAtUtc = now
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            EntityType: "ProjectTaxOverrideRequest",
            EntityId: entity.Id.ToString(),
            Action: request.Approve ? "PROJECT_TAX_OVERRIDE_APPROVED" : "PROJECT_TAX_OVERRIDE_RETURNED",
            Details: $"{entity.Project.Code}: {entity.ReviewComments}",
            CountryCode: entity.CountryCode), cancellationToken);

        return AuthResult<ProjectTaxOverrideDto>.Ok(MapDto(entity));
    }

    private static ProjectTaxOverrideDto MapDto(ProjectTaxOverrideRequest x) => new(
        x.Id,
        x.ProjectId,
        x.Project?.Code ?? string.Empty,
        x.Project?.Name ?? string.Empty,
        x.CountryCode,
        x.RequestedVatRate,
        x.RequestedWhtRate,
        x.Reason,
        x.Status,
        x.SubmittedBy,
        x.SubmittedAtUtc,
        x.ReviewedBy,
        x.ReviewedAtUtc,
        x.ReviewComments);

    private bool IsCountryAllowed(string countryCode) =>
        _currentUser.IsGlobalScope ||
        string.Equals(_currentUser.CountryCode, countryCode, StringComparison.OrdinalIgnoreCase);
}
