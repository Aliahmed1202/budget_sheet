using System.Text.Json;
using HammerBudget.Application.Auth;
using HammerBudget.Application.ChangeRequests;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Finance;
using HammerBudget.Application.Forecasts;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.Infrastructure.ChangeRequests;

public sealed class ChangeRequestService : IChangeRequestService
{
    private static readonly HashSet<string> AllowedScopes = new(StringComparer.OrdinalIgnoreCase)
    {
        "GA_LINE",
        "SITE_TYPE"
    };

    private readonly AppDbContext _dbContext;
    private readonly ICurrentUserService _currentUser;
    private readonly IFinanceEngine _financeEngine;
    private readonly IAuditService _audit;

    public ChangeRequestService(
        AppDbContext dbContext,
        ICurrentUserService currentUser,
        IFinanceEngine financeEngine,
        IAuditService audit)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _financeEngine = financeEngine;
        _audit = audit;
    }

    public async Task<AuthResult<IReadOnlyList<ChangeRequestDto>>> GetChangeRequestsAsync(
        string? countryCode,
        int? fiscalYear,
        CancellationToken cancellationToken = default)
    {
        IQueryable<ForecastChangeRequest> query = _dbContext.ForecastChangeRequests
            .AsNoTracking()
            .Include(cr => cr.Forecast)
            .Include(cr => cr.ProposedChanges);

        if (!string.IsNullOrWhiteSpace(countryCode))
        {
            string cc = countryCode.Trim().ToUpperInvariant();
            if (!IsCountryAllowed(cc))
            {
                return AuthResult<IReadOnlyList<ChangeRequestDto>>.Fail(403, $"Forbidden: cannot access change requests for '{cc}'.");
            }
            query = query.Where(cr => cr.Forecast != null && cr.Forecast.CountryCode == cc);
        }
        else if (!_currentUser.IsGlobalScope)
        {
            string cc = _currentUser.CountryCode ?? string.Empty;
            query = query.Where(cr => cr.Forecast != null && cr.Forecast.CountryCode == cc);
        }

        if (fiscalYear.HasValue)
        {
            query = query.Where(cr => cr.Forecast != null && cr.Forecast.FiscalYear == fiscalYear.Value);
        }

        List<ForecastChangeRequest> list = await query
            .OrderByDescending(cr => cr.SubmittedAtUtc)
            .ToListAsync(cancellationToken);

        return AuthResult<IReadOnlyList<ChangeRequestDto>>.Ok(list.Select(MapDto).ToList());
    }

    public async Task<AuthResult<ChangeRequestDto>> CreateChangeRequestAsync(
        CreateChangeRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.COUNTRY_MANAGER)
        {
            return AuthResult<ChangeRequestDto>.Fail(403, "Only Country Managers can submit Forecast Change Requests.");
        }

        AnnualForecast? forecast = await _dbContext.AnnualForecasts
            .Include(f => f.Country)
            .FirstOrDefaultAsync(f => f.Id == request.ForecastId, cancellationToken);

        if (forecast is null)
        {
            return AuthResult<ChangeRequestDto>.Fail(404, "Annual forecast not found.");
        }

        if (!IsCountryAllowed(forecast.CountryCode))
        {
            return AuthResult<ChangeRequestDto>.Fail(403, $"Forbidden: cannot submit change request for '{forecast.CountryCode}'.");
        }

        if (forecast.Status != ForecastStatus.APPROVED_LOCKED)
        {
            return AuthResult<ChangeRequestDto>.Fail(422, "Change Requests can only be submitted for APPROVED_LOCKED forecasts (BR-05).");
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return AuthResult<ChangeRequestDto>.Fail(422, "A written business justification is required.");
        }

        if (request.ProposedChanges is null || request.ProposedChanges.Count == 0)
        {
            return AuthResult<ChangeRequestDto>.Fail(422, "At least one proposed line change is required.");
        }

        foreach (ProposedLineChangeInput ch in request.ProposedChanges)
        {
            if (!AllowedScopes.Contains(ch.EntityScope))
            {
                return AuthResult<ChangeRequestDto>.Fail(422, $"Unsupported EntityScope '{ch.EntityScope}'. Expected GA_LINE or SITE_TYPE.");
            }
            if (ch.MonthIndex < 1 || ch.MonthIndex > 12)
            {
                return AuthResult<ChangeRequestDto>.Fail(422, $"Invalid MonthIndex {ch.MonthIndex}. Must be 1..12.");
            }
            if (string.IsNullOrWhiteSpace(ch.MetricKey))
            {
                return AuthResult<ChangeRequestDto>.Fail(422, "MetricKey is required for each proposed line change.");
            }
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        ForecastChangeRequest entity = new()
        {
            Id = Guid.NewGuid(),
            ForecastId = forecast.Id,
            BaseVersion = forecast.Version,
            Status = ChangeRequestStatus.PENDING,
            Reason = request.Reason.Trim(),
            SubmittedBy = _currentUser.Email ?? "system",
            SubmittedAtUtc = now,
            Forecast = forecast,
            ProposedChanges = request.ProposedChanges.Select(c => new ProposedLineChange
            {
                Id = Guid.NewGuid(),
                ProjectId = c.ProjectId,
                EntityScope = c.EntityScope.Trim().ToUpperInvariant(),
                MetricKey = c.MetricKey.Trim(),
                MonthIndex = c.MonthIndex,
                OldValue = c.OldValue,
                NewValue = c.NewValue,
                DeltaValue = c.NewValue - c.OldValue
            }).ToList()
        };

        _dbContext.ForecastChangeRequests.Add(entity);
        _dbContext.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            TargetRole = UserRole.HIGH_BOARD,
            CountryCode = forecast.CountryCode,
            Severity = NotificationSeverity.WARNING,
            Title = "Forecast Change Request Submitted",
            Message = $"{_currentUser.FullName} submitted a Change Request for {forecast.CountryCode} {forecast.FiscalYear} (v{forecast.Version}).",
            LinkUrl = "/board",
            CreatedAtUtc = now
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            EntityType: "ForecastChangeRequest",
            EntityId: entity.Id.ToString(),
            Action: "CHANGE_REQUEST_SUBMITTED",
            Details: $"Submitted {entity.ProposedChanges.Count} line changes on v{forecast.Version}: {entity.Reason}",
            CountryCode: forecast.CountryCode), cancellationToken);

        return AuthResult<ChangeRequestDto>.Ok(MapDto(entity));
    }

    public async Task<AuthResult<ChangeRequestDto>> ReviewChangeRequestAsync(
        Guid changeRequestId,
        ReviewDecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.HIGH_BOARD)
        {
            return AuthResult<ChangeRequestDto>.Fail(403, "Only High Board members can approve or return Change Requests.");
        }

        ForecastChangeRequest? cr = await _dbContext.ForecastChangeRequests
            .Include(x => x.ProposedChanges)
            .Include(x => x.Forecast!)
                .ThenInclude(f => f.Country)
            .Include(x => x.Forecast!)
                .ThenInclude(f => f.GaLines)
            .Include(x => x.Forecast!)
                .ThenInclude(f => f.ProjectLines)
                    .ThenInclude(pl => pl.SiteTypes)
            .Include(x => x.Forecast!)
                .ThenInclude(f => f.ProjectLines)
                    .ThenInclude(pl => pl.SubcoLines)
            .Include(x => x.Forecast!)
                .ThenInclude(f => f.ProjectLines)
                    .ThenInclude(pl => pl.MaterialLines)
            .Include(x => x.Forecast!)
                .ThenInclude(f => f.ProjectLines)
                    .ThenInclude(pl => pl.CogsOtherDetails)
            .Include(x => x.Forecast!)
                .ThenInclude(f => f.ProjectLines)
                    .ThenInclude(pl => pl.MiscLines)
            .Include(x => x.Forecast!)
                .ThenInclude(f => f.ProjectLines)
                    .ThenInclude(pl => pl.Milestones)
            .Include(x => x.Forecast!)
                .ThenInclude(f => f.ResourceLines)
            .Include(x => x.Forecast!)
                .ThenInclude(f => f.CashFlowInput)
            .FirstOrDefaultAsync(x => x.Id == changeRequestId, cancellationToken);

        if (cr is null || cr.Forecast is null)
        {
            return AuthResult<ChangeRequestDto>.Fail(404, "Change Request not found.");
        }

        if (cr.Status != ChangeRequestStatus.PENDING)
        {
            return AuthResult<ChangeRequestDto>.Fail(422, $"Change Request is already {cr.Status}.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;

        if (!request.Approve)
        {
            if (string.IsNullOrWhiteSpace(request.Comments))
            {
                return AuthResult<ChangeRequestDto>.Fail(422, "Comments are required when returning a Change Request (BR-04).");
            }

            cr.Status = ChangeRequestStatus.RETURNED;
            cr.ReviewedBy = _currentUser.Email;
            cr.ReviewedAtUtc = now;
            cr.ReviewComments = request.Comments.Trim();

            _dbContext.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                TargetRole = UserRole.COUNTRY_MANAGER,
                CountryCode = cr.Forecast.CountryCode,
                Severity = NotificationSeverity.WARNING,
                Title = "Change Request Returned",
                Message = $"High Board returned Change Request for {cr.Forecast.CountryCode} {cr.Forecast.FiscalYear}: {cr.ReviewComments}",
                LinkUrl = "/manager/changes",
                CreatedAtUtc = now
            });

            await _dbContext.SaveChangesAsync(cancellationToken);

            await _audit.WriteAsync(new AuditWriteRequest(
                EntityType: "ForecastChangeRequest",
                EntityId: cr.Id.ToString(),
                Action: "CHANGE_REQUEST_RETURNED",
                Details: cr.ReviewComments,
                CountryCode: cr.Forecast.CountryCode), cancellationToken);

            return AuthResult<ChangeRequestDto>.Ok(MapDto(cr));
        }

        // Approve: apply proposed changes, increment version, and write immutable snapshot (BR-06)
        AnnualForecast forecast = cr.Forecast;
        foreach (ProposedLineChange change in cr.ProposedChanges)
        {
            if (string.Equals(change.EntityScope, "GA_LINE", StringComparison.OrdinalIgnoreCase))
            {
                ForecastGaLine? gaLine = null;
                if (Guid.TryParse(change.MetricKey, out Guid gaId))
                {
                    gaLine = forecast.GaLines.FirstOrDefault(g => g.Id == gaId);
                }
                gaLine ??= forecast.GaLines.FirstOrDefault(g =>
                    string.Equals($"{g.Department}|{g.Category}", change.MetricKey, StringComparison.OrdinalIgnoreCase));

                if (gaLine is null)
                {
                    return AuthResult<ChangeRequestDto>.Fail(422, $"Target G&A line '{change.MetricKey}' not found on forecast.");
                }
                SetGaMonthValue(gaLine, change.MonthIndex, change.NewValue);
            }
            else if (string.Equals(change.EntityScope, "SITE_TYPE", StringComparison.OrdinalIgnoreCase))
            {
                ForecastSiteType? siteType = null;
                if (Guid.TryParse(change.MetricKey, out Guid stId))
                {
                    siteType = forecast.ProjectLines.SelectMany(pl => pl.SiteTypes).FirstOrDefault(st => st.Id == stId);
                }
                siteType ??= forecast.ProjectLines
                    .Where(pl => !change.ProjectId.HasValue || pl.ProjectId == change.ProjectId.Value)
                    .SelectMany(pl => pl.SiteTypes)
                    .FirstOrDefault(st => string.Equals(st.TypeCode, change.MetricKey, StringComparison.OrdinalIgnoreCase));

                if (siteType is null)
                {
                    return AuthResult<ChangeRequestDto>.Fail(422, $"Target Site Type '{change.MetricKey}' not found on forecast.");
                }
                SetSiteTypeMonthValue(siteType, change.MonthIndex, change.NewValue);
            }
        }

        forecast.Version += 1;
        forecast.UpdatedAtUtc = now;

        ForecastPnlResult pnl = _financeEngine.ComputeForecastPnl(forecast);
        string snapshotJson = JsonSerializer.Serialize(new
        {
            forecast.Id,
            forecast.CountryCode,
            forecast.FiscalYear,
            forecast.Version,
            SalesLocal = pnl.TotalSales,
            EbitdaLocal = pnl.TotalGrossProfit - pnl.TotalGa,
            NetProfitLocal = pnl.TotalNetProfit,
            ChangeRequestId = cr.Id,
            Reason = cr.Reason
        });

        _dbContext.ForecastVersionSnapshots.Add(new ForecastVersionSnapshot
        {
            Id = Guid.NewGuid(),
            ForecastId = forecast.Id,
            Version = forecast.Version,
            Status = forecast.Status,
            SnapshotJson = snapshotJson,
            CreatedBy = _currentUser.Email ?? "system",
            CreatedAtUtc = now
        });

        cr.Status = ChangeRequestStatus.APPROVED;
        cr.ReviewedBy = _currentUser.Email;
        cr.ReviewedAtUtc = now;
        cr.ReviewComments = string.IsNullOrWhiteSpace(request.Comments) ? "Approved by High Board." : request.Comments.Trim();

        _dbContext.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            TargetRole = UserRole.COUNTRY_MANAGER,
            CountryCode = forecast.CountryCode,
            Severity = NotificationSeverity.INFO,
            Title = "Change Request Approved",
            Message = $"Change Request approved for {forecast.CountryCode} {forecast.FiscalYear}. Forecast is now v{forecast.Version}.",
            LinkUrl = "/manager/changes",
            CreatedAtUtc = now
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            EntityType: "ForecastChangeRequest",
            EntityId: cr.Id.ToString(),
            Action: "CHANGE_REQUEST_APPROVED",
            Details: $"Approved CR; forecast {forecast.CountryCode} {forecast.FiscalYear} bumped to v{forecast.Version}",
            CountryCode: forecast.CountryCode), cancellationToken);

        return AuthResult<ChangeRequestDto>.Ok(MapDto(cr));
    }

    public async Task<AuthResult<IReadOnlyList<ForecastVersionDto>>> GetForecastVersionsAsync(
        Guid forecastId,
        CancellationToken cancellationToken = default)
    {
        AnnualForecast? forecast = await _dbContext.AnnualForecasts
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == forecastId, cancellationToken);

        if (forecast is null)
        {
            return AuthResult<IReadOnlyList<ForecastVersionDto>>.Fail(404, "Annual forecast not found.");
        }

        if (!IsCountryAllowed(forecast.CountryCode))
        {
            return AuthResult<IReadOnlyList<ForecastVersionDto>>.Fail(403, $"Forbidden: cannot view versions for '{forecast.CountryCode}'.");
        }

        List<ForecastVersionSnapshot> snapshots = await _dbContext.ForecastVersionSnapshots
            .AsNoTracking()
            .Where(v => v.ForecastId == forecastId)
            .OrderByDescending(v => v.Version)
            .ToListAsync(cancellationToken);

        List<ForecastVersionDto> result = snapshots.Select(s =>
        {
            decimal sales = 0m, ebitda = 0m, net = 0m;
            try
            {
                using JsonDocument doc = JsonDocument.Parse(s.SnapshotJson);
                if (doc.RootElement.TryGetProperty("SalesLocal", out JsonElement sEl) && sEl.TryGetDecimal(out decimal sv)) sales = sv;
                if (doc.RootElement.TryGetProperty("EbitdaLocal", out JsonElement eEl) && eEl.TryGetDecimal(out decimal ev)) ebitda = ev;
                if (doc.RootElement.TryGetProperty("NetProfitLocal", out JsonElement nEl) && nEl.TryGetDecimal(out decimal nv)) net = nv;
            }
            catch
            {
                // Ignore malformed historical JSON; return 0s
            }
            return new ForecastVersionDto(s.Id, s.ForecastId, s.Version, s.Status, s.CreatedBy, s.CreatedAtUtc, sales, ebitda, net);
        }).ToList();

        return AuthResult<IReadOnlyList<ForecastVersionDto>>.Ok(result);
    }

    private static ChangeRequestDto MapDto(ForecastChangeRequest cr) => new(
        cr.Id,
        cr.ForecastId,
        cr.Forecast?.CountryCode ?? string.Empty,
        cr.Forecast?.FiscalYear ?? 0,
        cr.BaseVersion,
        cr.Status,
        cr.Reason,
        cr.SubmittedBy,
        cr.SubmittedAtUtc,
        cr.ReviewedBy,
        cr.ReviewedAtUtc,
        cr.ReviewComments,
        cr.ProposedChanges.Select(p => new ProposedLineChangeDto(
            p.Id,
            p.ProjectId,
            p.EntityScope,
            p.MetricKey,
            p.MonthIndex,
            p.OldValue,
            p.NewValue,
            p.DeltaValue)).ToList());

    private static void SetGaMonthValue(ForecastGaLine line, int monthIndex, decimal value)
    {
        switch (monthIndex)
        {
            case 1: line.M01 = value; break;
            case 2: line.M02 = value; break;
            case 3: line.M03 = value; break;
            case 4: line.M04 = value; break;
            case 5: line.M05 = value; break;
            case 6: line.M06 = value; break;
            case 7: line.M07 = value; break;
            case 8: line.M08 = value; break;
            case 9: line.M09 = value; break;
            case 10: line.M10 = value; break;
            case 11: line.M11 = value; break;
            case 12: line.M12 = value; break;
        }
    }

    private static void SetSiteTypeMonthValue(ForecastSiteType st, int monthIndex, decimal value)
    {
        switch (monthIndex)
        {
            case 1: st.M01 = value; break;
            case 2: st.M02 = value; break;
            case 3: st.M03 = value; break;
            case 4: st.M04 = value; break;
            case 5: st.M05 = value; break;
            case 6: st.M06 = value; break;
            case 7: st.M07 = value; break;
            case 8: st.M08 = value; break;
            case 9: st.M09 = value; break;
            case 10: st.M10 = value; break;
            case 11: st.M11 = value; break;
            case 12: st.M12 = value; break;
        }
    }

    private bool IsCountryAllowed(string countryCode) =>
        _currentUser.IsGlobalScope ||
        string.Equals(_currentUser.CountryCode, countryCode, StringComparison.OrdinalIgnoreCase);
}
