using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Finance;
using HammerBudget.Application.Hr;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.Infrastructure.Hr;

public sealed class HrStaffService : IHrStaffService
{
    private readonly AppDbContext _dbContext;
    private readonly ICurrentUserService _currentUser;
    private readonly IFinanceEngine _financeEngine;
    private readonly IAuditService _audit;

    public HrStaffService(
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

    public async Task<AuthResult<HrStaffWorkspaceDto>> GetStaffWorkspaceAsync(
        string countryCode,
        int fiscalYear,
        CancellationToken cancellationToken = default)
    {
        string cc = countryCode.Trim().ToUpperInvariant();
        if (!IsCountryAllowed(cc))
        {
            return AuthResult<HrStaffWorkspaceDto>.Fail(403, $"Forbidden: cannot access HR staff for '{cc}'.");
        }

        if (_currentUser.Role == UserRole.COUNTRY_FINANCE)
        {
            return AuthResult<HrStaffWorkspaceDto>.Fail(403, "Country Finance does not have access to the HR Staff workspace.");
        }

        AnnualForecast? forecast = await _dbContext.AnnualForecasts
            .Include(f => f.Country)
            .Include(f => f.ResourceLines)
            .FirstOrDefaultAsync(f => f.CountryCode == cc && f.FiscalYear == fiscalYear, cancellationToken);

        if (forecast is null)
        {
            Country? country = await _dbContext.Countries
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.CountryCode == cc && c.IsActive, cancellationToken);
            if (country is null)
            {
                return AuthResult<HrStaffWorkspaceDto>.Fail(404, $"Country '{cc}' not found.");
            }

            forecast = new AnnualForecast
            {
                Id = Guid.NewGuid(),
                CountryCode = cc,
                FiscalYear = fiscalYear,
                Version = 1,
                Status = ForecastStatus.DRAFT,
                UpdatedAtUtc = DateTimeOffset.UtcNow,
                Country = country
            };
            _dbContext.AnnualForecasts.Add(forecast);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return AuthResult<HrStaffWorkspaceDto>.Ok(MapWorkspace(forecast));
    }

    public async Task<AuthResult<HrStaffWorkspaceDto>> SaveStaffAsync(
        string countryCode,
        int fiscalYear,
        SaveHrStaffRequest request,
        CancellationToken cancellationToken = default)
    {
        string cc = countryCode.Trim().ToUpperInvariant();
        if (!IsCountryAllowed(cc))
        {
            return AuthResult<HrStaffWorkspaceDto>.Fail(403, $"Forbidden: cannot modify HR staff for '{cc}'.");
        }

        if (_currentUser.Role != UserRole.COUNTRY_HR)
        {
            return AuthResult<HrStaffWorkspaceDto>.Fail(403, "Only Country HR can update the HR Staff & Salaries roster.");
        }

        AnnualForecast? forecast = await _dbContext.AnnualForecasts
            .Include(f => f.Country)
            .Include(f => f.ResourceLines)
            .FirstOrDefaultAsync(f => f.CountryCode == cc && f.FiscalYear == fiscalYear, cancellationToken);

        if (forecast is null)
        {
            return AuthResult<HrStaffWorkspaceDto>.Fail(404, $"Forecast for '{cc}' ({fiscalYear}) not found.");
        }

        if (forecast.Status == ForecastStatus.APPROVED_LOCKED)
        {
            return AuthResult<HrStaffWorkspaceDto>.Fail(422, "Forecast is APPROVED_LOCKED. Staff salaries cannot be modified directly.");
        }

        foreach (UpsertHrStaffLineDto item in request.Staff)
        {
            if (string.IsNullOrWhiteSpace(item.FullName) || string.IsNullOrWhiteSpace(item.Position))
            {
                return AuthResult<HrStaffWorkspaceDto>.Fail(422, "Full Name and Position are required for every staff member.");
            }
            if (item.StartMonth < 1 || item.StartMonth > 12 || item.EndMonth < item.StartMonth || item.EndMonth > 12)
            {
                return AuthResult<HrStaffWorkspaceDto>.Fail(422, $"Invalid start/end months for '{item.FullName}'.");
            }
            if (item.TrainingMonth < 1 || item.TrainingMonth > 12 || item.CoursesMonth < 1 || item.CoursesMonth > 12)
            {
                return AuthResult<HrStaffWorkspaceDto>.Fail(422, $"Invalid training/courses month for '{item.FullName}'.");
            }
            if (item.NetSalaryLocal < 0 || item.SalaryTaxLocal < 0 || item.SocInsEmpLocal < 0 ||
                item.SocInsCoLocal < 0 || item.TrainingAmountLocal < 0 || item.CoursesAmountLocal < 0)
            {
                return AuthResult<HrStaffWorkspaceDto>.Fail(422, $"Compensation amounts cannot be negative for '{item.FullName}'.");
            }
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        Dictionary<Guid, ForecastResourceLine> existingById = forecast.ResourceLines.ToDictionary(r => r.Id);
        HashSet<Guid> retainedIds = new();

        foreach (UpsertHrStaffLineDto item in request.Staff)
        {
            if (item.Id.HasValue && existingById.TryGetValue(item.Id.Value, out ForecastResourceLine? existing))
            {
                retainedIds.Add(existing.Id);
                // BR-07 & BR-08: HR updates compensation/dates only; ProjectId & AllocationType are preserved untouched.
                existing.EmployeeId = item.EmployeeId.Trim();
                existing.FullName = item.FullName.Trim();
                existing.Position = item.Position.Trim();
                existing.StartMonth = item.StartMonth;
                existing.EndMonth = item.EndMonth;
                existing.NetSalaryLocal = item.NetSalaryLocal;
                existing.SalaryTaxLocal = item.SalaryTaxLocal;
                existing.SocInsEmpLocal = item.SocInsEmpLocal;
                existing.SocInsCoLocal = item.SocInsCoLocal;
                existing.TrainingAmountLocal = item.TrainingAmountLocal;
                existing.TrainingMonth = item.TrainingMonth;
                existing.CoursesAmountLocal = item.CoursesAmountLocal;
                existing.CoursesMonth = item.CoursesMonth;
                existing.ImportedBy = _currentUser.Email;
                existing.ImportedAtUtc = now;
            }
            else
            {
                ForecastResourceLine created = new()
                {
                    Id = Guid.NewGuid(),
                    ForecastId = forecast.Id,
                    // BR-08: New HR staff always start UNASSIGNED with ProjectId = null.
                    AllocationType = ResourceAllocationType.UNASSIGNED,
                    ProjectId = null,
                    EmployeeId = item.EmployeeId.Trim(),
                    FullName = item.FullName.Trim(),
                    Position = item.Position.Trim(),
                    StartMonth = item.StartMonth,
                    EndMonth = item.EndMonth,
                    NetSalaryLocal = item.NetSalaryLocal,
                    SalaryTaxLocal = item.SalaryTaxLocal,
                    SocInsEmpLocal = item.SocInsEmpLocal,
                    SocInsCoLocal = item.SocInsCoLocal,
                    TrainingAmountLocal = item.TrainingAmountLocal,
                    TrainingMonth = item.TrainingMonth,
                    CoursesAmountLocal = item.CoursesAmountLocal,
                    CoursesMonth = item.CoursesMonth,
                    Source = DataSourceChannel.MANUAL,
                    ImportedBy = _currentUser.Email,
                    ImportedAtUtc = now
                };
                forecast.ResourceLines.Add(created);
                _dbContext.ForecastResourceLines.Add(created);
            }
        }

        foreach (ForecastResourceLine line in forecast.ResourceLines)
        {
            if (line.Id != Guid.Empty && !retainedIds.Contains(line.Id) && existingById.ContainsKey(line.Id))
            {
                line.IsDeleted = true;
                line.DeletedAtUtc = now;
                line.DeletedBy = _currentUser.Email;
            }
        }

        forecast.UpdatedAtUtc = now;

        _dbContext.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            TargetRole = UserRole.COUNTRY_MANAGER,
            CountryCode = cc,
            Severity = NotificationSeverity.INFO,
            Title = "HR Staff Roster Updated",
            Message = $"{_currentUser.FullName} updated HR staff salaries for {cc} ({fiscalYear}).",
            LinkUrl = $"/forecasts/{cc}/{fiscalYear}",
            CreatedAtUtc = now
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            EntityType: "AnnualForecast",
            EntityId: forecast.Id.ToString(),
            Action: "HR_STAFF_UPDATED",
            Details: $"HR updated {request.Staff.Count} staff lines for {cc} {fiscalYear}",
            CountryCode: cc), cancellationToken);

        // Reload active (non-soft-deleted) lines so workspace reflects exact persisted state
        AnnualForecast refreshed = await _dbContext.AnnualForecasts
            .AsNoTracking()
            .Include(f => f.Country)
            .Include(f => f.ResourceLines)
            .FirstAsync(f => f.Id == forecast.Id, cancellationToken);

        return AuthResult<HrStaffWorkspaceDto>.Ok(MapWorkspace(refreshed));
    }

    private HrStaffWorkspaceDto MapWorkspace(AnnualForecast forecast)
    {
        List<HrStaffLineDto> lines = forecast.ResourceLines
            .OrderBy(r => r.AllocationType == ResourceAllocationType.UNASSIGNED ? 0 : 1)
            .ThenBy(r => r.FullName)
            .Select(r =>
            {
                decimal monthly = r.NetSalaryLocal + r.SalaryTaxLocal + r.SocInsEmpLocal + r.SocInsCoLocal;
                decimal annual = _financeEngine.ComputeResourceLineMonthlyCost(r).Sum();
                return new HrStaffLineDto(
                    r.Id,
                    r.EmployeeId,
                    r.FullName,
                    r.Position,
                    r.AllocationType,
                    r.StartMonth,
                    r.EndMonth,
                    r.NetSalaryLocal,
                    r.SalaryTaxLocal,
                    r.SocInsEmpLocal,
                    r.SocInsCoLocal,
                    r.TrainingAmountLocal,
                    r.TrainingMonth,
                    r.CoursesAmountLocal,
                    r.CoursesMonth,
                    monthly,
                    annual);
            })
            .ToList();

        int unassigned = lines.Count(l => l.AllocationType == ResourceAllocationType.UNASSIGNED);
        int assigned = lines.Count - unassigned;
        decimal totalAnnual = lines.Sum(l => l.AnnualCostLocal);

        return new HrStaffWorkspaceDto(
            forecast.Id,
            forecast.CountryCode,
            forecast.Country?.Name ?? forecast.CountryCode,
            forecast.Country?.CurrencyCode ?? "XOF",
            forecast.FiscalYear,
            forecast.Status,
            forecast.Version,
            lines.Count,
            unassigned,
            assigned,
            totalAnnual,
            lines);
    }

    private bool IsCountryAllowed(string countryCode) =>
        _currentUser.IsGlobalScope ||
        string.Equals(_currentUser.CountryCode, countryCode, StringComparison.OrdinalIgnoreCase);
}
