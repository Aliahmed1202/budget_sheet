using System.Text.Json;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Finance;
using HammerBudget.Application.Forecasts;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.Infrastructure.Forecasts;

public sealed class ForecastService : IForecastService
{
    private static readonly HashSet<string> AllowedMiscQbCodes = new(StringComparer.Ordinal)
    {
        "2004", "2005", "2007", "20082", "20083", "20091", "20092", "2011", "2012",
        "2013", "2016", "2018", "20201", "20202", "2021", "2022", "20231", "20232",
        "20233", "2026", "2027", "2028", "20292", "20293", "20323", "2033", "2036",
        "20372", "20373", "20374", "2038", "2039", "2040", "2041", "2043", "2044"
    };

    private readonly AppDbContext _dbContext;
    private readonly ICurrentUserService _currentUser;
    private readonly IFinanceEngine _financeEngine;
    private readonly IAuditService _audit;

    public ForecastService(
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

    public async Task<AuthResult<ForecastWorkspaceDto>> GetWorkspaceAsync(
        string countryCode,
        int fiscalYear,
        CancellationToken cancellationToken = default)
    {
        string cc = countryCode.Trim().ToUpperInvariant();
        if (!IsCountryAllowed(cc))
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(403, $"Forbidden: cannot access forecast for '{cc}'.");
        }

        if (_currentUser.Role == UserRole.COUNTRY_HR)
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(403, "Country HR does not have access to Annual Forecasts.");
        }

        AnnualForecast? forecast = await LoadForecastGraphAsync(cc, fiscalYear, cancellationToken);
        if (forecast is null)
        {
            Country? country = await _dbContext.Countries.AsNoTracking().FirstOrDefaultAsync(c => c.CountryCode == cc && c.IsActive, cancellationToken);
            if (country is null)
            {
                return AuthResult<ForecastWorkspaceDto>.Fail(404, $"Unknown country '{cc}'.");
            }

            forecast = new AnnualForecast
            {
                Id = Guid.NewGuid(),
                CountryCode = cc,
                FiscalYear = fiscalYear,
                Version = 1,
                Status = ForecastStatus.DRAFT,
                AssignedPreparerRole = UserRole.COUNTRY_MANAGER,
                UpdatedAtUtc = DateTimeOffset.UtcNow,
                CashFlowInput = new ForecastCashFlowInput
                {
                    Id = Guid.NewGuid(),
                    Source = DataSourceChannel.MANUAL,
                    ImportedBy = _currentUser.Email,
                    ImportedAtUtc = DateTimeOffset.UtcNow
                }
            };
            _dbContext.AnnualForecasts.Add(forecast);
            await _dbContext.SaveChangesAsync(cancellationToken);
            forecast = await LoadForecastGraphAsync(cc, fiscalYear, cancellationToken);
        }

        return AuthResult<ForecastWorkspaceDto>.Ok(await BuildWorkspaceDtoAsync(forecast!, cancellationToken));
    }

    public async Task<AuthResult<ForecastWorkspaceDto>> SaveDraftAsync(
        Guid forecastId,
        SaveForecastDraftRequest request,
        CancellationToken cancellationToken = default)
    {
        AnnualForecast? forecast = await LoadForecastGraphByIdAsync(forecastId, cancellationToken);
        if (forecast is null)
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(404, "Annual forecast not found.");
        }

        var guard = ValidateEditableByCurrentUser(forecast);
        if (guard is not null)
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(guard.Value.Status, guard.Value.Message);
        }

        if (!CheckRowVersion(forecast, request.RowVersionBase64))
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(409, "Forecast was modified by another session. Reload before saving.");
        }

        // BR-10: Every project's 1st-4th milestones must sum to 100%
        var projectLookup = await _dbContext.Projects
            .Where(p => p.CountryCode == forecast.CountryCode && !p.IsDeleted)
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var invalidMilestoneProjects = new List<string>();
        foreach (var plDto in request.ProjectLines)
        {
            decimal sum = plDto.Milestones.Sum(m => m.BillingPct);
            if (Math.Abs(sum - 1m) > 0.0001m)
            {
                string code = projectLookup.TryGetValue(plDto.ProjectId, out var p) ? p.Code : plDto.ProjectId.ToString();
                invalidMilestoneProjects.Add($"{code} ({sum * 100m:0.##}%)");
            }
        }
        if (invalidMilestoneProjects.Count > 0)
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(
                422,
                $"BR-10: Milestones must sum to 100% for every project. Offending: {string.Join(", ", invalidMilestoneProjects)}");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        string actor = _currentUser.Email ?? "SYSTEM";

        // Update ProjectLines
        var existingLines = forecast.ProjectLines.ToDictionary(l => l.Id);
        foreach (var plDto in request.ProjectLines)
        {
            if (!existingLines.TryGetValue(plDto.Id, out var entity)) continue;

            entity.SalesInputMode = plDto.SalesInputMode;
            entity.AvgPriceLocal = Math.Max(0m, plDto.AvgPriceLocal);
            SetAvgQtyArray(entity, Pad12(plDto.MonthlyActivityCountOverride));
            entity.PaymentTermsValue = Math.Max(0m, plDto.PaymentTermsValue);
            entity.PaymentTermsUnit = plDto.PaymentTermsUnit;
            SetAccruedArray(entity, Pad12(plDto.AccruedInvoicingScheduleLocal));
            entity.OpenAssumptions = plDto.OpenAssumptions;

            // Replace SiteTypes
            _dbContext.ForecastSiteTypes.RemoveRange(entity.SiteTypes);
            entity.SiteTypes.Clear();
            foreach (var st in plDto.SiteTypes)
            {
                decimal[] q = Pad12(st.MonthlyQty);
                var stEntity = new ForecastSiteType
                {
                    Id = st.Id == Guid.Empty ? Guid.NewGuid() : st.Id,
                    ForecastProjectLineId = entity.Id,
                    TypeCode = st.TypeCode.Trim(),
                    Description = st.Description.Trim(),
                    UnitPriceLocal = Math.Max(0m, st.UnitPriceLocal),
                    M01 = q[0], M02 = q[1], M03 = q[2], M04 = q[3], M05 = q[4], M06 = q[5],
                    M07 = q[6], M08 = q[7], M09 = q[8], M10 = q[9], M11 = q[10], M12 = q[11],
                    Source = DataSourceChannel.MANUAL, SourceRef = "FORECAST_BUILDER", ImportedBy = actor, ImportedAtUtc = now
                };
                _dbContext.ForecastSiteTypes.Add(stEntity);
                entity.SiteTypes.Add(stEntity);
            }

            // Replace SubcoLines
            _dbContext.ForecastSubcoLines.RemoveRange(entity.SubcoLines);
            entity.SubcoLines.Clear();
            foreach (var s in plDto.SubcoLines)
            {
                var subEntity = new ForecastSubcoLine
                {
                    Id = s.Id == Guid.Empty ? Guid.NewGuid() : s.Id,
                    ForecastProjectLineId = entity.Id,
                    SiteTypeCode = s.SiteTypeCode.Trim(),
                    Description = s.Description.Trim(),
                    SubcoPct = Math.Clamp(s.SubcoPct, 0m, 1m),
                    AvgCostLocal = Math.Max(0m, s.AvgCostLocal),
                    Source = DataSourceChannel.MANUAL, SourceRef = "FORECAST_BUILDER", ImportedBy = actor, ImportedAtUtc = now
                };
                _dbContext.ForecastSubcoLines.Add(subEntity);
                entity.SubcoLines.Add(subEntity);
            }

            // Replace MaterialLines
            _dbContext.ForecastMaterialLines.RemoveRange(entity.MaterialLines);
            entity.MaterialLines.Clear();
            foreach (var m in plDto.MaterialLines)
            {
                var matEntity = new ForecastMaterialLine
                {
                    Id = m.Id == Guid.Empty ? Guid.NewGuid() : m.Id,
                    ForecastProjectLineId = entity.Id,
                    SiteTypeCode = m.SiteTypeCode.Trim(),
                    ItemDescription = m.ItemDescription.Trim(),
                    UnitsPerSite = Math.Max(0m, m.UnitsPerSite),
                    UnitCostLocal = Math.Max(0m, m.UnitCostLocal),
                    Source = DataSourceChannel.MANUAL, SourceRef = "FORECAST_BUILDER", ImportedBy = actor, ImportedAtUtc = now
                };
                _dbContext.ForecastMaterialLines.Add(matEntity);
                entity.MaterialLines.Add(matEntity);
            }

            // Replace CogsOtherDetails
            _dbContext.ForecastCogsOtherDetails.RemoveRange(entity.CogsOtherDetails);
            entity.CogsOtherDetails.Clear();
            foreach (var d in plDto.CogsOtherDetails)
            {
                decimal[] q = Pad12(d.MonthlyQty);
                var othEntity = new ForecastCogsOtherDetail
                {
                    Id = d.Id == Guid.Empty ? Guid.NewGuid() : d.Id,
                    ForecastProjectLineId = entity.Id,
                    Category = d.Category,
                    ItemType = d.ItemType,
                    Description = d.Description,
                    QbAccountCode = d.QbAccountCode,
                    Unit = d.Unit,
                    IsUsed = d.IsUsed,
                    UnitRateLocal = Math.Max(0m, d.UnitRateLocal),
                    M01 = q[0], M02 = q[1], M03 = q[2], M04 = q[3], M05 = q[4], M06 = q[5],
                    M07 = q[6], M08 = q[7], M09 = q[8], M10 = q[9], M11 = q[10], M12 = q[11],
                    Source = DataSourceChannel.MANUAL, SourceRef = "FORECAST_BUILDER", ImportedBy = actor, ImportedAtUtc = now
                };
                _dbContext.ForecastCogsOtherDetails.Add(othEntity);
                entity.CogsOtherDetails.Add(othEntity);
            }

            // Replace MiscLines (BR-16)
            _dbContext.ForecastMiscLines.RemoveRange(entity.MiscLines);
            entity.MiscLines.Clear();
            foreach (var misc in plDto.MiscLines)
            {
                decimal[] amt = Pad12(misc.MonthlyAmountLocal);
                string qb = AllowedMiscQbCodes.Contains(misc.QbAccountCode) ? misc.QbAccountCode : "2041";
                var miscEntity = new ForecastMiscLine
                {
                    Id = misc.Id == Guid.Empty ? Guid.NewGuid() : misc.Id,
                    ForecastProjectLineId = entity.Id,
                    Description = misc.Description,
                    QbAccountCode = qb,
                    M01 = amt[0], M02 = amt[1], M03 = amt[2], M04 = amt[3], M05 = amt[4], M06 = amt[5],
                    M07 = amt[6], M08 = amt[7], M09 = amt[8], M10 = amt[9], M11 = amt[10], M12 = amt[11],
                    Source = DataSourceChannel.MANUAL, SourceRef = "FORECAST_BUILDER", ImportedBy = actor, ImportedAtUtc = now
                };
                _dbContext.ForecastMiscLines.Add(miscEntity);
                entity.MiscLines.Add(miscEntity);
            }

            // Replace Milestones
            _dbContext.ForecastMilestones.RemoveRange(entity.Milestones);
            entity.Milestones.Clear();
            foreach (var ms in plDto.Milestones)
            {
                var msEntity = new ForecastMilestone
                {
                    Id = ms.Id == Guid.Empty ? Guid.NewGuid() : ms.Id,
                    ForecastProjectLineId = entity.Id,
                    SlotOrder = ms.SlotOrder,
                    BillingPct = Math.Clamp(ms.BillingPct, 0m, 1m),
                    DurationValue = Math.Max(0m, ms.DurationValue),
                    DurationUnit = ms.DurationUnit,
                    Source = DataSourceChannel.MANUAL, SourceRef = "FORECAST_BUILDER", ImportedBy = actor, ImportedAtUtc = now
                };
                _dbContext.ForecastMilestones.Add(msEntity);
                entity.Milestones.Add(msEntity);
            }
        }

        // Update Resource Allocations (HR staff assignment to Project / GA / UNASSIGNED)
        var resMap = forecast.ResourceLines.ToDictionary(r => r.Id);
        foreach (var alloc in request.ResourceAllocations)
        {
            if (resMap.TryGetValue(alloc.ResourceId, out var res))
            {
                res.AllocationType = alloc.AllocationType;
                res.ProjectId = alloc.AllocationType == ResourceAllocationType.PROJECT ? alloc.ProjectId : null;
            }
        }

        // Replace Country G&A Lines
        foreach (var existingGa in forecast.GaLines)
        {
            existingGa.IsDeleted = true;
            existingGa.DeletedAtUtc = now;
            existingGa.DeletedBy = actor;
        }
        foreach (var ga in request.GaLines)
        {
            decimal[] amt = Pad12(ga.MonthlyAmountLocal);
            var gaEntity = new ForecastGaLine
            {
                Id = Guid.NewGuid(),
                ForecastId = forecast.Id,
                Department = ga.Department.Trim(),
                Category = ga.Category.Trim(),
                QbAccountCode = ga.QbAccountCode.Trim(),
                M01 = amt[0], M02 = amt[1], M03 = amt[2], M04 = amt[3], M05 = amt[4], M06 = amt[5],
                M07 = amt[6], M08 = amt[7], M09 = amt[8], M10 = amt[9], M11 = amt[10], M12 = amt[11],
                Source = DataSourceChannel.MANUAL, SourceRef = "FORECAST_BUILDER", ImportedBy = actor, ImportedAtUtc = now
            };
            _dbContext.ForecastGaLines.Add(gaEntity);
            forecast.GaLines.Add(gaEntity);
        }

        // Update Cash Flow Inputs
        forecast.CashFlowInput ??= new ForecastCashFlowInput { Id = Guid.NewGuid(), ForecastId = forecast.Id };
        forecast.CashFlowInput.OpeningCashLocal = request.CashFlowInput.OpeningCashLocal;
        SetCashFlowArrays(forecast.CashFlowInput, request.CashFlowInput);

        // Update Country-Level Other Revenue
        if (request.OtherRevenue is not null)
        {
            SetOtherRevenueArrays(forecast, request.OtherRevenue);
        }

        // Update Country-Level Other Expenses (3 lines or total)
        if (request.OtherExpensesBreakdown is not null)
        {
            SetOtherExpensesBreakdownArrays(forecast, request.OtherExpensesBreakdown);
        }
        else if (request.OtherExpensesLocal is not null)
        {
            SetOtherExpensesArrays(forecast, request.OtherExpensesLocal);
        }

        // Enforce formula-driven Consultancy Expat = 3% of Monthly Country Sales
        var updatedPnl = _financeEngine.ComputeForecastPnl(forecast, 1m);
        foreach (var ga in forecast.GaLines.Where(g => !g.IsDeleted && IsConsultancyExpat(g.Category)))
        {
            ga.M01 = Math.Round(0.03m * updatedPnl.MonthlySales[0], 2);
            ga.M02 = Math.Round(0.03m * updatedPnl.MonthlySales[1], 2);
            ga.M03 = Math.Round(0.03m * updatedPnl.MonthlySales[2], 2);
            ga.M04 = Math.Round(0.03m * updatedPnl.MonthlySales[3], 2);
            ga.M05 = Math.Round(0.03m * updatedPnl.MonthlySales[4], 2);
            ga.M06 = Math.Round(0.03m * updatedPnl.MonthlySales[5], 2);
            ga.M07 = Math.Round(0.03m * updatedPnl.MonthlySales[6], 2);
            ga.M08 = Math.Round(0.03m * updatedPnl.MonthlySales[7], 2);
            ga.M09 = Math.Round(0.03m * updatedPnl.MonthlySales[8], 2);
            ga.M10 = Math.Round(0.03m * updatedPnl.MonthlySales[9], 2);
            ga.M11 = Math.Round(0.03m * updatedPnl.MonthlySales[10], 2);
            ga.M12 = Math.Round(0.03m * updatedPnl.MonthlySales[11], 2);
        }

        forecast.UpdatedAtUtc = now;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            "AnnualForecast",
            forecast.Id.ToString(),
            "FORECAST_DRAFT_SAVED",
            $"Saved draft for {forecast.CountryCode} {forecast.FiscalYear} (v{forecast.Version}).",
            forecast.CountryCode), cancellationToken);

        AnnualForecast reloaded = (await LoadForecastGraphByIdAsync(forecast.Id, cancellationToken))!;
        return AuthResult<ForecastWorkspaceDto>.Ok(await BuildWorkspaceDtoAsync(reloaded, cancellationToken));
    }

    public async Task<AuthResult<ForecastWorkspaceDto>> AddProjectAsync(
        Guid forecastId,
        AddProjectRequest request,
        CancellationToken cancellationToken = default)
    {
        AnnualForecast? forecast = await LoadForecastGraphByIdAsync(forecastId, cancellationToken);
        if (forecast is null)
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(404, "Annual forecast not found.");
        }

        var guard = ValidateEditableByCurrentUser(forecast);
        if (guard is not null)
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(guard.Value.Status, guard.Value.Message);
        }

        string code = request.Code.Trim().ToUpperInvariant();
        bool duplicate = await _dbContext.Projects.AnyAsync(
            p => p.CountryCode == forecast.CountryCode && p.Code == code && !p.IsDeleted,
            cancellationToken);
        if (duplicate)
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(409, $"Project code '{code}' already exists in {forecast.CountryCode}.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        string actor = _currentUser.Email ?? "SYSTEM";

        var project = new Project
        {
            Id = Guid.NewGuid(),
            Code = code,
            CountryCode = forecast.CountryCode,
            Customer = request.Customer.Trim(),
            Name = request.Name.Trim(),
            Sector = request.Sector.Trim(),
            QbCostCenter = request.QbCostCenter.Trim(),
            PaymentTermsValue = Math.Max(0m, request.PaymentTermsValue),
            PaymentTermsUnit = request.PaymentTermsUnit,
            OpeningAccruedRevenueLocal = Math.Max(0m, request.OpeningAccruedRevenueLocal),
            OpeningAccountsReceivableLocal = Math.Max(0m, request.OpeningAccountsReceivableLocal),
            Status = ProjectStatus.ACTIVE,
            Source = DataSourceChannel.MANUAL,
            SourceRef = "FORECAST_BUILDER",
            ImportedBy = actor,
            ImportedAtUtc = now
        };
        _dbContext.Projects.Add(project);

        var line = new ForecastProjectLine
        {
            Id = Guid.NewGuid(),
            ForecastId = forecast.Id,
            ProjectId = project.Id,
            SalesInputMode = SalesInputMode.ACTIVITY_DETAIL,
            PaymentTermsValue = project.PaymentTermsValue,
            PaymentTermsUnit = project.PaymentTermsUnit,
            Source = DataSourceChannel.MANUAL,
            SourceRef = "FORECAST_BUILDER",
            ImportedBy = actor,
            ImportedAtUtc = now
        };
        if (request.AccruedInvoicingSchedule is { Length: 12 })
        {
            SetAccruedArray(line, Pad12(request.AccruedInvoicingSchedule));
        }
        line.Milestones.Add(new ForecastMilestone
        {
            Id = Guid.NewGuid(),
            ForecastProjectLineId = line.Id,
            SlotOrder = 1,
            BillingPct = 1.0m,
            DurationValue = 30m,
            DurationUnit = DurationUnit.DAYS,
            Source = DataSourceChannel.MANUAL,
            SourceRef = "FORECAST_BUILDER",
            ImportedBy = actor,
            ImportedAtUtc = now
        });

        _dbContext.ForecastProjectLines.Add(line);
        forecast.ProjectLines.Add(line);
        forecast.UpdatedAtUtc = now;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            "Project",
            project.Id.ToString(),
            "PROJECT_ADDED",
            $"Added project {project.Code} ({project.Name}) to {forecast.CountryCode} {forecast.FiscalYear}.",
            forecast.CountryCode), cancellationToken);

        AnnualForecast reloaded = (await LoadForecastGraphByIdAsync(forecast.Id, cancellationToken))!;
        return AuthResult<ForecastWorkspaceDto>.Ok(await BuildWorkspaceDtoAsync(reloaded, cancellationToken));
    }

    public async Task<AuthResult<ForecastWorkspaceDto>> DelegatePreparerAsync(
        Guid forecastId,
        DelegateForecastRequest request,
        CancellationToken cancellationToken = default)
    {
        AnnualForecast? forecast = await LoadForecastGraphByIdAsync(forecastId, cancellationToken);
        if (forecast is null) return AuthResult<ForecastWorkspaceDto>.Fail(404, "Annual forecast not found.");
        if (!IsCountryAllowed(forecast.CountryCode) ||
            _currentUser.Role is not (UserRole.COUNTRY_MANAGER or UserRole.SYSTEM_ADMIN))
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(403, "Only Country Manager or System Admin can assign forecast preparation.");
        }
        if (forecast.Status is not (ForecastStatus.DRAFT or ForecastStatus.RETURNED))
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(409, $"Cannot delegate while forecast is {forecast.Status}.");
        }
        if (request.TargetRole is not (UserRole.COUNTRY_MANAGER or UserRole.COUNTRY_FINANCE))
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(422, "Target preparer role must be COUNTRY_MANAGER or COUNTRY_FINANCE.");
        }

        forecast.AssignedPreparerRole = request.TargetRole;
        forecast.FinanceDelegationRequestStatus = null;
        forecast.UpdatedAtUtc = DateTimeOffset.UtcNow;

        _dbContext.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            TargetRole = request.TargetRole,
            CountryCode = forecast.CountryCode,
            Severity = NotificationSeverity.ACTION_REQUIRED,
            Title = "Annual Forecast ownership updated",
            Message = $"Annual Forecast {forecast.CountryCode} {forecast.FiscalYear} is now assigned to {request.TargetRole}.",
            LinkUrl = "/manager/forecast",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(new AuditWriteRequest("AnnualForecast", forecast.Id.ToString(), "FORECAST_DELEGATED", $"Assigned preparer to {request.TargetRole}.", forecast.CountryCode), cancellationToken);

        return AuthResult<ForecastWorkspaceDto>.Ok(await BuildWorkspaceDtoAsync(forecast, cancellationToken));
    }

    public async Task<AuthResult<ForecastWorkspaceDto>> RequestFinanceDelegationAsync(
        Guid forecastId,
        FinanceDelegationRequestDto request,
        CancellationToken cancellationToken = default)
    {
        AnnualForecast? forecast = await LoadForecastGraphByIdAsync(forecastId, cancellationToken);
        if (forecast is null) return AuthResult<ForecastWorkspaceDto>.Fail(404, "Annual forecast not found.");
        if (!IsCountryAllowed(forecast.CountryCode) || _currentUser.Role != UserRole.COUNTRY_FINANCE)
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(403, "Only Country Finance can request Annual Plan delegation.");
        }
        if (forecast.Status is not (ForecastStatus.DRAFT or ForecastStatus.RETURNED))
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(409, $"Cannot request delegation while forecast is {forecast.Status}.");
        }

        forecast.FinanceDelegationRequestStatus = DelegationRequestStatus.PENDING;
        forecast.FinanceDelegationRequestNote = request.Note;
        forecast.FinanceDelegationRequestedBy = _currentUser.Email;
        forecast.FinanceDelegationRequestedAtUtc = DateTimeOffset.UtcNow;

        _dbContext.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            TargetRole = UserRole.COUNTRY_MANAGER,
            CountryCode = forecast.CountryCode,
            Severity = NotificationSeverity.ACTION_REQUIRED,
            Title = "Finance requested Annual Plan access",
            Message = $"{_currentUser.FullName ?? _currentUser.Email} requested to fill {forecast.CountryCode} {forecast.FiscalYear}.",
            LinkUrl = "/manager",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(new AuditWriteRequest("AnnualForecast", forecast.Id.ToString(), "FINANCE_DELEGATION_REQUESTED", $"Finance requested access. Note: {request.Note}", forecast.CountryCode), cancellationToken);

        return AuthResult<ForecastWorkspaceDto>.Ok(await BuildWorkspaceDtoAsync(forecast, cancellationToken));
    }

    public async Task<AuthResult<ForecastWorkspaceDto>> RespondFinanceDelegationAsync(
        Guid forecastId,
        RespondDelegationRequest request,
        CancellationToken cancellationToken = default)
    {
        AnnualForecast? forecast = await LoadForecastGraphByIdAsync(forecastId, cancellationToken);
        if (forecast is null) return AuthResult<ForecastWorkspaceDto>.Fail(404, "Annual forecast not found.");
        if (!IsCountryAllowed(forecast.CountryCode) || _currentUser.Role != UserRole.COUNTRY_MANAGER)
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(403, "Only the Country Manager can respond to delegation requests.");
        }

        forecast.FinanceDelegationRequestStatus = request.Approve ? DelegationRequestStatus.APPROVED : DelegationRequestStatus.DECLINED;
        if (request.Approve)
        {
            forecast.AssignedPreparerRole = UserRole.COUNTRY_FINANCE;
        }
        forecast.UpdatedAtUtc = DateTimeOffset.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(new AuditWriteRequest("AnnualForecast", forecast.Id.ToString(), request.Approve ? "FINANCE_DELEGATION_APPROVED" : "FINANCE_DELEGATION_DECLINED", request.Note ?? string.Empty, forecast.CountryCode), cancellationToken);

        return AuthResult<ForecastWorkspaceDto>.Ok(await BuildWorkspaceDtoAsync(forecast, cancellationToken));
    }

    public async Task<AuthResult<ForecastWorkspaceDto>> SubmitForecastAsync(
        Guid forecastId,
        CancellationToken cancellationToken = default)
    {
        AnnualForecast? forecast = await LoadForecastGraphByIdAsync(forecastId, cancellationToken);
        if (forecast is null) return AuthResult<ForecastWorkspaceDto>.Fail(404, "Annual forecast not found.");

        var guard = ValidateEditableByCurrentUser(forecast);
        if (guard is not null) return AuthResult<ForecastWorkspaceDto>.Fail(guard.Value.Status, guard.Value.Message);

        foreach (var pl in forecast.ProjectLines)
        {
            if (!_financeEngine.ValidateMilestonesSumTo100(pl.Milestones))
            {
                return AuthResult<ForecastWorkspaceDto>.Fail(422, "BR-10: All project milestones must sum to 100% before submitting.");
            }
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        forecast.SubmittedBy = _currentUser.Email;
        forecast.SubmittedAtUtc = now;
        forecast.UpdatedAtUtc = now;

        // BR-03: Finance-prepared plan goes to PENDING_MANAGER_APPROVAL, never straight to High Board
        forecast.Status = forecast.AssignedPreparerRole == UserRole.COUNTRY_FINANCE
            ? ForecastStatus.PENDING_MANAGER_APPROVAL
            : ForecastStatus.SUBMITTED;

        _dbContext.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            TargetRole = forecast.Status == ForecastStatus.PENDING_MANAGER_APPROVAL ? UserRole.COUNTRY_MANAGER : UserRole.HIGH_BOARD,
            CountryCode = forecast.Status == ForecastStatus.PENDING_MANAGER_APPROVAL ? forecast.CountryCode : null,
            Severity = NotificationSeverity.ACTION_REQUIRED,
            Title = "Annual Forecast submitted for review",
            Message = $"{forecast.CountryCode} {forecast.FiscalYear} moved to {forecast.Status}.",
            LinkUrl = forecast.Status == ForecastStatus.PENDING_MANAGER_APPROVAL ? "/manager" : "/board/approvals",
            CreatedAtUtc = now
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(new AuditWriteRequest("AnnualForecast", forecast.Id.ToString(), "FORECAST_SUBMITTED", $"Submitted forecast -> {forecast.Status}.", forecast.CountryCode), cancellationToken);

        return AuthResult<ForecastWorkspaceDto>.Ok(await BuildWorkspaceDtoAsync(forecast, cancellationToken));
    }

    public async Task<AuthResult<ForecastWorkspaceDto>> ManagerReviewAsync(
        Guid forecastId,
        ReviewDecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        AnnualForecast? forecast = await LoadForecastGraphByIdAsync(forecastId, cancellationToken);
        if (forecast is null) return AuthResult<ForecastWorkspaceDto>.Fail(404, "Annual forecast not found.");
        if (!IsCountryAllowed(forecast.CountryCode) || _currentUser.Role != UserRole.COUNTRY_MANAGER)
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(403, "Only Country Manager can review Finance-submitted forecasts.");
        }
        if (forecast.Status != ForecastStatus.PENDING_MANAGER_APPROVAL)
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(409, $"Forecast must be PENDING_MANAGER_APPROVAL (current: {forecast.Status}).");
        }
        if (!request.Approve && string.IsNullOrWhiteSpace(request.Comments))
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(422, "BR-04: Review comments are mandatory when returning a forecast.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        forecast.ReviewComments = request.Comments;
        forecast.Status = request.Approve ? ForecastStatus.SUBMITTED : ForecastStatus.DRAFT;
        forecast.UpdatedAtUtc = now;

        await _dbContext.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(new AuditWriteRequest(
            "AnnualForecast",
            forecast.Id.ToString(),
            request.Approve ? "MANAGER_FORWARDED_FORECAST" : "MANAGER_RETURNED_FORECAST",
            request.Approve ? "Country Manager approved and forwarded to High Board." : $"Returned to Country Finance: {request.Comments}",
            forecast.CountryCode), cancellationToken);

        return AuthResult<ForecastWorkspaceDto>.Ok(await BuildWorkspaceDtoAsync(forecast, cancellationToken));
    }

    public async Task<AuthResult<ForecastWorkspaceDto>> BoardReviewAsync(
        Guid forecastId,
        ReviewDecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        AnnualForecast? forecast = await LoadForecastGraphByIdAsync(forecastId, cancellationToken);
        if (forecast is null) return AuthResult<ForecastWorkspaceDto>.Fail(404, "Annual forecast not found.");
        if (_currentUser.Role != UserRole.HIGH_BOARD)
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(403, "Only High Board can approve or return submitted forecasts.");
        }
        if (forecast.Status != ForecastStatus.SUBMITTED)
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(409, $"Forecast must be SUBMITTED (current: {forecast.Status}).");
        }
        if (!request.Approve && string.IsNullOrWhiteSpace(request.Comments))
        {
            return AuthResult<ForecastWorkspaceDto>.Fail(422, "BR-04: Review comments are mandatory when returning a forecast.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        forecast.ReviewComments = request.Comments;
        forecast.UpdatedAtUtc = now;

        if (request.Approve)
        {
            forecast.Status = ForecastStatus.APPROVED_LOCKED;
            forecast.ApprovedBy = _currentUser.Email;
            forecast.ApprovedAtUtc = now;

            var pnl = _financeEngine.ComputeForecastPnl(forecast, 1m);
            _dbContext.ForecastVersionSnapshots.Add(new ForecastVersionSnapshot
            {
                Id = Guid.NewGuid(),
                ForecastId = forecast.Id,
                Version = forecast.Version,
                Status = ForecastStatus.APPROVED_LOCKED,
                SnapshotJson = JsonSerializer.Serialize(pnl),
                CreatedBy = _currentUser.Email ?? "HIGH_BOARD",
                CreatedAtUtc = now
            });
        }
        else
        {
            forecast.Status = ForecastStatus.RETURNED;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(new AuditWriteRequest(
            "AnnualForecast",
            forecast.Id.ToString(),
            request.Approve ? "BOARD_APPROVED_LOCKED" : "BOARD_RETURNED_FORECAST",
            request.Approve ? $"High Board approved & locked v{forecast.Version}." : $"High Board returned: {request.Comments}",
            forecast.CountryCode), cancellationToken);

        return AuthResult<ForecastWorkspaceDto>.Ok(await BuildWorkspaceDtoAsync(forecast, cancellationToken));
    }

    private (int Status, string Message)? ValidateEditableByCurrentUser(AnnualForecast forecast)
    {
        if (!IsCountryAllowed(forecast.CountryCode))
        {
            return (403, $"Forbidden: cannot edit forecast for '{forecast.CountryCode}'.");
        }

        if (forecast.Status == ForecastStatus.APPROVED_LOCKED)
        {
            return (409, "BR-05: Forecast is APPROVED_LOCKED. Submit a Change Request instead.");
        }

        if (forecast.Status is not (ForecastStatus.DRAFT or ForecastStatus.RETURNED))
        {
            return (409, $"Forecast cannot be edited in status '{forecast.Status}'.");
        }

        if (_currentUser.Role != forecast.AssignedPreparerRole)
        {
            return (403, $"BR-02: Forecast is currently assigned to {forecast.AssignedPreparerRole}.");
        }

        return null;
    }

    private bool IsCountryAllowed(string countryCode) =>
        _currentUser.IsGlobalScope ||
        string.Equals(_currentUser.CountryCode, countryCode, StringComparison.OrdinalIgnoreCase);

    public async Task<AuthResult<FinanceForecastAccessDto>> GetFinanceAccessStatusAsync(
        int fiscalYear,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.COUNTRY_FINANCE)
        {
            return AuthResult<FinanceForecastAccessDto>.Ok(
                new FinanceForecastAccessDto(true, UserRole.COUNTRY_MANAGER, ForecastStatus.DRAFT));
        }

        string cc = (_currentUser.CountryCode ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(cc))
        {
            return AuthResult<FinanceForecastAccessDto>.Ok(
                new FinanceForecastAccessDto(false, UserRole.COUNTRY_MANAGER, ForecastStatus.DRAFT));
        }

        var row = await _dbContext.AnnualForecasts
            .AsNoTracking()
            .Where(f => f.CountryCode == cc && f.FiscalYear == fiscalYear)
            .Select(f => new { f.AssignedPreparerRole, f.Status })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return AuthResult<FinanceForecastAccessDto>.Ok(
                new FinanceForecastAccessDto(false, UserRole.COUNTRY_MANAGER, ForecastStatus.DRAFT));
        }

        return AuthResult<FinanceForecastAccessDto>.Ok(new FinanceForecastAccessDto(
            row.AssignedPreparerRole == UserRole.COUNTRY_FINANCE,
            row.AssignedPreparerRole,
            row.Status));
    }

    public async Task<AuthResult<IReadOnlyList<ForecastAssignmentRowDto>>> ListAssignmentsAsync(
        int fiscalYear,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.SYSTEM_ADMIN)
        {
            return AuthResult<IReadOnlyList<ForecastAssignmentRowDto>>.Fail(
                403,
                "Only System Admin can list forecast assignments across countries.");
        }

        List<Country> countries = await _dbContext.Countries
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.CountryCode)
            .ToListAsync(cancellationToken);

        List<AnnualForecast> forecasts = await _dbContext.AnnualForecasts
            .Where(f => f.FiscalYear == fiscalYear)
            .ToListAsync(cancellationToken);

        var fcByCountry = forecasts.ToDictionary(f => f.CountryCode, StringComparer.OrdinalIgnoreCase);
        bool createdAny = false;

        foreach (var c in countries)
        {
            if (fcByCountry.ContainsKey(c.CountryCode)) continue;

            var blank = new AnnualForecast
            {
                Id = Guid.NewGuid(),
                CountryCode = c.CountryCode,
                FiscalYear = fiscalYear,
                Version = 1,
                Status = ForecastStatus.DRAFT,
                AssignedPreparerRole = UserRole.COUNTRY_MANAGER,
                UpdatedAtUtc = DateTimeOffset.UtcNow,
                CashFlowInput = new ForecastCashFlowInput
                {
                    Id = Guid.NewGuid(),
                    Source = DataSourceChannel.MANUAL,
                    ImportedBy = _currentUser.Email,
                    ImportedAtUtc = DateTimeOffset.UtcNow
                }
            };
            _dbContext.AnnualForecasts.Add(blank);
            fcByCountry[c.CountryCode] = blank;
            createdAny = true;
        }

        if (createdAny)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        List<ForecastAssignmentRowDto> result = countries.Select(c =>
        {
            AnnualForecast fc = fcByCountry[c.CountryCode];
            return new ForecastAssignmentRowDto(
                fc.Id,
                c.CountryCode,
                c.Name,
                fc.FiscalYear,
                fc.Status,
                fc.AssignedPreparerRole);
        }).ToList();

        return AuthResult<IReadOnlyList<ForecastAssignmentRowDto>>.Ok(result);
    }

    private static bool CheckRowVersion(AnnualForecast forecast, string rowVersionBase64)
    {
        try
        {
            byte[] expected = Convert.FromBase64String(rowVersionBase64);
            return forecast.RowVersion.SequenceEqual(expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private Task<AnnualForecast?> LoadForecastGraphAsync(string countryCode, int fiscalYear, CancellationToken cancellationToken) =>
        _dbContext.AnnualForecasts
            .Include(f => f.Country)
            .Include(f => f.ProjectLines).ThenInclude(l => l.SiteTypes)
            .Include(f => f.ProjectLines).ThenInclude(l => l.SubcoLines)
            .Include(f => f.ProjectLines).ThenInclude(l => l.MaterialLines)
            .Include(f => f.ProjectLines).ThenInclude(l => l.CogsOtherDetails)
            .Include(f => f.ProjectLines).ThenInclude(l => l.MiscLines)
            .Include(f => f.ProjectLines).ThenInclude(l => l.Milestones)
            .Include(f => f.ResourceLines)
            .Include(f => f.GaLines)
            .Include(f => f.OpeningLiabilityLines)
            .Include(f => f.CashFlowInput)
            .AsSplitQuery()
            .FirstOrDefaultAsync(f => f.CountryCode == countryCode && f.FiscalYear == fiscalYear, cancellationToken);

    private Task<AnnualForecast?> LoadForecastGraphByIdAsync(Guid forecastId, CancellationToken cancellationToken) =>
        _dbContext.AnnualForecasts
            .Include(f => f.Country)
            .Include(f => f.ProjectLines).ThenInclude(l => l.SiteTypes)
            .Include(f => f.ProjectLines).ThenInclude(l => l.SubcoLines)
            .Include(f => f.ProjectLines).ThenInclude(l => l.MaterialLines)
            .Include(f => f.ProjectLines).ThenInclude(l => l.CogsOtherDetails)
            .Include(f => f.ProjectLines).ThenInclude(l => l.MiscLines)
            .Include(f => f.ProjectLines).ThenInclude(l => l.Milestones)
            .Include(f => f.ResourceLines)
            .Include(f => f.GaLines)
            .Include(f => f.OpeningLiabilityLines)
            .Include(f => f.CashFlowInput)
            .AsSplitQuery()
            .FirstOrDefaultAsync(f => f.Id == forecastId, cancellationToken);

    private async Task<ForecastWorkspaceDto> BuildWorkspaceDtoAsync(AnnualForecast forecast, CancellationToken cancellationToken)
    {
        Country country = forecast.Country ?? await _dbContext.Countries.AsNoTracking().FirstAsync(c => c.CountryCode == forecast.CountryCode, cancellationToken);
        CountryTaxFxRate taxFx = await _dbContext.CountryTaxFxRates
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.CountryCode == forecast.CountryCode && t.FiscalYear == forecast.FiscalYear, cancellationToken)
            ?? new CountryTaxFxRate { CountryCode = forecast.CountryCode, FiscalYear = forecast.FiscalYear, FxRateToUsd = 1m, VatRate = 0.18m, WhtRate = 0.03m };

        List<Project> projects = await _dbContext.Projects
            .AsNoTracking()
            .Where(p => p.CountryCode == forecast.CountryCode && !p.IsDeleted)
            .OrderBy(p => p.Code)
            .ToListAsync(cancellationToken);

        projects = projects.OrderBy(p => p.Code, NaturalStringComparer.Instance).ToList();
        var projectOrder = projects.Select((p, idx) => (p.Id, idx)).ToDictionary(x => x.Id, x => x.idx);

        var projectMap = projects.ToDictionary(p => p.Id);
        var (resByProject, _) = _financeEngine.ComputeResourcesRollup(forecast.ResourceLines);
        var pnl = _financeEngine.ComputeForecastPnl(forecast, 1m);
        var cashFlowRows = _financeEngine.ComputeCountryCashFlow(forecast, taxFx, projects, 1m);

        var metricsByProject = new Dictionary<Guid, ProjectMetricsResult>();
        var invoicingByProject = new Dictionary<Guid, ProjectInvoicingResult>();

        foreach (var pl in forecast.ProjectLines)
        {
            decimal[]? resOverride = resByProject.TryGetValue(pl.ProjectId, out var r) ? r : new decimal[12];
            projectMap.TryGetValue(pl.ProjectId, out var proj);
            decimal effVat = proj?.VatRateOverride ?? taxFx.VatRate;
            decimal effWht = proj?.WhtRateOverride ?? taxFx.WhtRate;
            metricsByProject[pl.ProjectId] = _financeEngine.ComputeProjectMetrics(
                pl,
                effVat,
                resOverride,
                forecast.ResourceLines.Where(x => !x.IsDeleted && x.AllocationType == ResourceAllocationType.PROJECT && x.ProjectId == pl.ProjectId));
            if (proj is not null)
            {
                invoicingByProject[pl.ProjectId] = _financeEngine.ComputeProjectBillingAndCashInflow(pl, proj, effVat, effWht);
            }
        }

        return new ForecastWorkspaceDto(
            forecast.Id,
            forecast.CountryCode,
            country.Name,
            country.CurrencyCode,
            country.CurrencyDecimals,
            forecast.FiscalYear,
            forecast.Version,
            forecast.Status,
            forecast.AssignedPreparerRole,
            forecast.FinanceDelegationRequestStatus,
            forecast.FinanceDelegationRequestNote,
            forecast.ReviewComments,
            Convert.ToBase64String(forecast.RowVersion),
            new TaxFxDto(taxFx.FxRateToUsd, taxFx.VatRate, taxFx.WhtRate),
            projects.Select(p => new ProjectSummaryDto(
                p.Id, p.Code, p.Customer, p.Name, p.Sector, p.QbCostCenter,
                p.PaymentTermsValue, p.PaymentTermsUnit, p.OpeningAccruedRevenueLocal,
                p.OpeningAccountsReceivableLocal, p.Status, p.VatRateOverride, p.WhtRateOverride)).ToList(),
            forecast.ProjectLines
                .OrderBy(pl => projectOrder.GetValueOrDefault(pl.ProjectId, int.MaxValue))
                .Select(pl => new ForecastProjectLineDto(
                pl.Id, pl.ProjectId, pl.SalesInputMode, pl.AvgPriceLocal,
                [pl.AvgQtyM01, pl.AvgQtyM02, pl.AvgQtyM03, pl.AvgQtyM04, pl.AvgQtyM05, pl.AvgQtyM06, pl.AvgQtyM07, pl.AvgQtyM08, pl.AvgQtyM09, pl.AvgQtyM10, pl.AvgQtyM11, pl.AvgQtyM12],
                pl.PaymentTermsValue, pl.PaymentTermsUnit,
                [pl.AccruedInvM01, pl.AccruedInvM02, pl.AccruedInvM03, pl.AccruedInvM04, pl.AccruedInvM05, pl.AccruedInvM06, pl.AccruedInvM07, pl.AccruedInvM08, pl.AccruedInvM09, pl.AccruedInvM10, pl.AccruedInvM11, pl.AccruedInvM12],
                pl.OpenAssumptions,
                pl.SiteTypes.Select(s => new SiteTypeDto(s.Id, s.TypeCode, s.Description, s.UnitPriceLocal, [s.M01, s.M02, s.M03, s.M04, s.M05, s.M06, s.M07, s.M08, s.M09, s.M10, s.M11, s.M12], s.Source)).ToList(),
                pl.SubcoLines.Select(s => new SubcoLineDto(s.Id, s.SiteTypeCode, s.Description, s.SubcoPct, s.AvgCostLocal, s.Source)).ToList(),
                pl.MaterialLines.Select(m => new MaterialLineDto(m.Id, m.SiteTypeCode, m.ItemDescription, m.UnitsPerSite, m.UnitCostLocal, m.Source)).ToList(),
                pl.CogsOtherDetails.Select(d => new CogsOtherDetailDto(d.Id, d.Category, d.ItemType, d.Description, d.QbAccountCode, d.Unit, d.IsUsed, d.UnitRateLocal, [d.M01, d.M02, d.M03, d.M04, d.M05, d.M06, d.M07, d.M08, d.M09, d.M10, d.M11, d.M12], d.Source)).ToList(),
                pl.MiscLines.Select(m => new MiscLineDto(m.Id, m.Description, m.QbAccountCode, [m.M01, m.M02, m.M03, m.M04, m.M05, m.M06, m.M07, m.M08, m.M09, m.M10, m.M11, m.M12], m.Source)).ToList(),
                pl.Milestones.OrderBy(m => m.SlotOrder).Select(m => new MilestoneDto(m.Id, m.SlotOrder, m.BillingPct, m.DurationValue, m.DurationUnit)).ToList())).ToList(),
            forecast.ResourceLines.Where(r => !r.IsDeleted).OrderBy(r => r.EmployeeId).Select(r => new ResourceLineDto(
                r.Id, r.AllocationType, r.ProjectId, r.EmployeeId, r.FullName, r.Position,
                r.StartMonth, r.EndMonth, r.NetSalaryLocal, r.SalaryTaxLocal, r.SocInsEmpLocal, r.SocInsCoLocal,
                r.TrainingAmountLocal, r.TrainingMonth, r.CoursesAmountLocal, r.CoursesMonth, r.Source)).ToList(),
            forecast.GaLines.Where(g => !g.IsDeleted).Select(g => new GaLineDto(
                g.Id, g.Department, g.Category, g.QbAccountCode,
                IsConsultancyExpat(g.Category)
                    ? Enumerable.Range(0, 12).Select(m => Math.Round(0.03m * pnl.MonthlySales[m], 2)).ToArray()
                    : [g.M01, g.M02, g.M03, g.M04, g.M05, g.M06, g.M07, g.M08, g.M09, g.M10, g.M11, g.M12],
                g.Source)).ToList(),
            forecast.CashFlowInput is null
                ? new CashFlowInputDto(0m, new decimal[12], new decimal[12], new decimal[12])
                : new CashFlowInputDto(
                    forecast.CashFlowInput.OpeningCashLocal,
                    [forecast.CashFlowInput.InvestingOutflowM01, forecast.CashFlowInput.InvestingOutflowM02, forecast.CashFlowInput.InvestingOutflowM03, forecast.CashFlowInput.InvestingOutflowM04, forecast.CashFlowInput.InvestingOutflowM05, forecast.CashFlowInput.InvestingOutflowM06, forecast.CashFlowInput.InvestingOutflowM07, forecast.CashFlowInput.InvestingOutflowM08, forecast.CashFlowInput.InvestingOutflowM09, forecast.CashFlowInput.InvestingOutflowM10, forecast.CashFlowInput.InvestingOutflowM11, forecast.CashFlowInput.InvestingOutflowM12],
                    [forecast.CashFlowInput.FinanceInflowM01, forecast.CashFlowInput.FinanceInflowM02, forecast.CashFlowInput.FinanceInflowM03, forecast.CashFlowInput.FinanceInflowM04, forecast.CashFlowInput.FinanceInflowM05, forecast.CashFlowInput.FinanceInflowM06, forecast.CashFlowInput.FinanceInflowM07, forecast.CashFlowInput.FinanceInflowM08, forecast.CashFlowInput.FinanceInflowM09, forecast.CashFlowInput.FinanceInflowM10, forecast.CashFlowInput.FinanceInflowM11, forecast.CashFlowInput.FinanceInflowM12],
                    [forecast.CashFlowInput.FinanceOutflowM01, forecast.CashFlowInput.FinanceOutflowM02, forecast.CashFlowInput.FinanceOutflowM03, forecast.CashFlowInput.FinanceOutflowM04, forecast.CashFlowInput.FinanceOutflowM05, forecast.CashFlowInput.FinanceOutflowM06, forecast.CashFlowInput.FinanceOutflowM07, forecast.CashFlowInput.FinanceOutflowM08, forecast.CashFlowInput.FinanceOutflowM09, forecast.CashFlowInput.FinanceOutflowM10, forecast.CashFlowInput.FinanceOutflowM11, forecast.CashFlowInput.FinanceOutflowM12]),
            pnl,
            metricsByProject,
            invoicingByProject,
            cashFlowRows,
            new OtherRevenueDto(
                [forecast.OtherRevenueSalesM01, forecast.OtherRevenueSalesM02, forecast.OtherRevenueSalesM03, forecast.OtherRevenueSalesM04, forecast.OtherRevenueSalesM05, forecast.OtherRevenueSalesM06, forecast.OtherRevenueSalesM07, forecast.OtherRevenueSalesM08, forecast.OtherRevenueSalesM09, forecast.OtherRevenueSalesM10, forecast.OtherRevenueSalesM11, forecast.OtherRevenueSalesM12],
                [forecast.OtherRevenueCogsM01, forecast.OtherRevenueCogsM02, forecast.OtherRevenueCogsM03, forecast.OtherRevenueCogsM04, forecast.OtherRevenueCogsM05, forecast.OtherRevenueCogsM06, forecast.OtherRevenueCogsM07, forecast.OtherRevenueCogsM08, forecast.OtherRevenueCogsM09, forecast.OtherRevenueCogsM10, forecast.OtherRevenueCogsM11, forecast.OtherRevenueCogsM12]),
            [forecast.OtherExpensesM01, forecast.OtherExpensesM02, forecast.OtherExpensesM03, forecast.OtherExpensesM04, forecast.OtherExpensesM05, forecast.OtherExpensesM06, forecast.OtherExpensesM07, forecast.OtherExpensesM08, forecast.OtherExpensesM09, forecast.OtherExpensesM10, forecast.OtherExpensesM11, forecast.OtherExpensesM12],
            new OtherExpensesBreakdownDto(
                [forecast.DepreciationExpensesM01, forecast.DepreciationExpensesM02, forecast.DepreciationExpensesM03, forecast.DepreciationExpensesM04, forecast.DepreciationExpensesM05, forecast.DepreciationExpensesM06, forecast.DepreciationExpensesM07, forecast.DepreciationExpensesM08, forecast.DepreciationExpensesM09, forecast.DepreciationExpensesM10, forecast.DepreciationExpensesM11, forecast.DepreciationExpensesM12],
                [forecast.ExchangeGainLossM01, forecast.ExchangeGainLossM02, forecast.ExchangeGainLossM03, forecast.ExchangeGainLossM04, forecast.ExchangeGainLossM05, forecast.ExchangeGainLossM06, forecast.ExchangeGainLossM07, forecast.ExchangeGainLossM08, forecast.ExchangeGainLossM09, forecast.ExchangeGainLossM10, forecast.ExchangeGainLossM11, forecast.ExchangeGainLossM12],
                [forecast.InterestExpenseM01, forecast.InterestExpenseM02, forecast.InterestExpenseM03, forecast.InterestExpenseM04, forecast.InterestExpenseM05, forecast.InterestExpenseM06, forecast.InterestExpenseM07, forecast.InterestExpenseM08, forecast.InterestExpenseM09, forecast.InterestExpenseM10, forecast.InterestExpenseM11, forecast.InterestExpenseM12]),
            forecast.OpeningLiabilityLines
                .OrderBy(x => x.SortOrder)
                .Select(x => new OpeningLiabilityLineDto(
                    x.Id,
                    x.LiabilityType,
                    x.Description,
                    x.CounterpartyOrAccount,
                    x.QbAccountCode,
                    x.OpeningBalanceLocal,
                    [x.M01, x.M02, x.M03, x.M04, x.M05, x.M06, x.M07, x.M08, x.M09, x.M10, x.M11, x.M12],
                    x.SortOrder))
                .ToList());
    }

    private static bool IsConsultancyExpat(string category) =>
        string.Equals(category.Trim(), "Consultancy Expat", StringComparison.OrdinalIgnoreCase);

    private static decimal[] Pad12(IReadOnlyList<decimal>? src)
    {
        var arr = new decimal[12];
        if (src is null) return arr;
        for (int i = 0; i < Math.Min(12, src.Count); i++) arr[i] = src[i];
        return arr;
    }

    private static void SetAvgQtyArray(ForecastProjectLine l, decimal[] a)
    {
        l.AvgQtyM01 = a[0]; l.AvgQtyM02 = a[1]; l.AvgQtyM03 = a[2]; l.AvgQtyM04 = a[3];
        l.AvgQtyM05 = a[4]; l.AvgQtyM06 = a[5]; l.AvgQtyM07 = a[6]; l.AvgQtyM08 = a[7];
        l.AvgQtyM09 = a[8]; l.AvgQtyM10 = a[9]; l.AvgQtyM11 = a[10]; l.AvgQtyM12 = a[11];
    }

    private static void SetAccruedArray(ForecastProjectLine l, decimal[] a)
    {
        l.AccruedInvM01 = a[0]; l.AccruedInvM02 = a[1]; l.AccruedInvM03 = a[2]; l.AccruedInvM04 = a[3];
        l.AccruedInvM05 = a[4]; l.AccruedInvM06 = a[5]; l.AccruedInvM07 = a[6]; l.AccruedInvM08 = a[7];
        l.AccruedInvM09 = a[8]; l.AccruedInvM10 = a[9]; l.AccruedInvM11 = a[10]; l.AccruedInvM12 = a[11];
    }

    private static void SetCashFlowArrays(ForecastCashFlowInput c, CashFlowInputDto dto)
    {
        decimal[] inv = Pad12(dto.InvestingOutflowLocal);
        decimal[] fi = Pad12(dto.FinanceInflowLocal);
        decimal[] fo = Pad12(dto.FinanceOutflowLocal);

        c.InvestingOutflowM01 = inv[0]; c.InvestingOutflowM02 = inv[1]; c.InvestingOutflowM03 = inv[2]; c.InvestingOutflowM04 = inv[3];
        c.InvestingOutflowM05 = inv[4]; c.InvestingOutflowM06 = inv[5]; c.InvestingOutflowM07 = inv[6]; c.InvestingOutflowM08 = inv[7];
        c.InvestingOutflowM09 = inv[8]; c.InvestingOutflowM10 = inv[9]; c.InvestingOutflowM11 = inv[10]; c.InvestingOutflowM12 = inv[11];

        c.FinanceInflowM01 = fi[0]; c.FinanceInflowM02 = fi[1]; c.FinanceInflowM03 = fi[2]; c.FinanceInflowM04 = fi[3];
        c.FinanceInflowM05 = fi[4]; c.FinanceInflowM06 = fi[5]; c.FinanceInflowM07 = fi[6]; c.FinanceInflowM08 = fi[7];
        c.FinanceInflowM09 = fi[8]; c.FinanceInflowM10 = fi[9]; c.FinanceInflowM11 = fi[10]; c.FinanceInflowM12 = fi[11];

        c.FinanceOutflowM01 = fo[0]; c.FinanceOutflowM02 = fo[1]; c.FinanceOutflowM03 = fo[2]; c.FinanceOutflowM04 = fo[3];
        c.FinanceOutflowM05 = fo[4]; c.FinanceOutflowM06 = fo[5]; c.FinanceOutflowM07 = fo[6]; c.FinanceOutflowM08 = fo[7];
        c.FinanceOutflowM09 = fo[8]; c.FinanceOutflowM10 = fo[9]; c.FinanceOutflowM11 = fo[10]; c.FinanceOutflowM12 = fo[11];
    }

    private static void SetOtherRevenueArrays(AnnualForecast f, OtherRevenueDto dto)
    {
        decimal[] s = Pad12(dto.SalesLocal);
        decimal[] c = Pad12(dto.CogsLocal);

        f.OtherRevenueSalesM01 = s[0]; f.OtherRevenueSalesM02 = s[1]; f.OtherRevenueSalesM03 = s[2]; f.OtherRevenueSalesM04 = s[3];
        f.OtherRevenueSalesM05 = s[4]; f.OtherRevenueSalesM06 = s[5]; f.OtherRevenueSalesM07 = s[6]; f.OtherRevenueSalesM08 = s[7];
        f.OtherRevenueSalesM09 = s[8]; f.OtherRevenueSalesM10 = s[9]; f.OtherRevenueSalesM11 = s[10]; f.OtherRevenueSalesM12 = s[11];

        f.OtherRevenueCogsM01 = c[0]; f.OtherRevenueCogsM02 = c[1]; f.OtherRevenueCogsM03 = c[2]; f.OtherRevenueCogsM04 = c[3];
        f.OtherRevenueCogsM05 = c[4]; f.OtherRevenueCogsM06 = c[5]; f.OtherRevenueCogsM07 = c[6]; f.OtherRevenueCogsM08 = c[7];
        f.OtherRevenueCogsM09 = c[8]; f.OtherRevenueCogsM10 = c[9]; f.OtherRevenueCogsM11 = c[10]; f.OtherRevenueCogsM12 = c[11];
    }

    private static void SetOtherExpensesArrays(AnnualForecast f, decimal[] src)
    {
        decimal[] e = Pad12(src);
        f.OtherExpensesM01 = e[0]; f.OtherExpensesM02 = e[1]; f.OtherExpensesM03 = e[2]; f.OtherExpensesM04 = e[3];
        f.OtherExpensesM05 = e[4]; f.OtherExpensesM06 = e[5]; f.OtherExpensesM07 = e[6]; f.OtherExpensesM08 = e[7];
        f.OtherExpensesM09 = e[8]; f.OtherExpensesM10 = e[9]; f.OtherExpensesM11 = e[10]; f.OtherExpensesM12 = e[11];
    }

    private static void SetOtherExpensesBreakdownArrays(AnnualForecast f, OtherExpensesBreakdownDto dto)
    {
        decimal[] d = Pad12(dto.DepreciationExpensesLocal);
        decimal[] ex = Pad12(dto.ExchangeGainLossLocal);
        decimal[] i = Pad12(dto.InterestExpenseLocal);

        f.DepreciationExpensesM01 = d[0]; f.DepreciationExpensesM02 = d[1]; f.DepreciationExpensesM03 = d[2]; f.DepreciationExpensesM04 = d[3];
        f.DepreciationExpensesM05 = d[4]; f.DepreciationExpensesM06 = d[5]; f.DepreciationExpensesM07 = d[6]; f.DepreciationExpensesM08 = d[7];
        f.DepreciationExpensesM09 = d[8]; f.DepreciationExpensesM10 = d[9]; f.DepreciationExpensesM11 = d[10]; f.DepreciationExpensesM12 = d[11];

        f.ExchangeGainLossM01 = ex[0]; f.ExchangeGainLossM02 = ex[1]; f.ExchangeGainLossM03 = ex[2]; f.ExchangeGainLossM04 = ex[3];
        f.ExchangeGainLossM05 = ex[4]; f.ExchangeGainLossM06 = ex[5]; f.ExchangeGainLossM07 = ex[6]; f.ExchangeGainLossM08 = ex[7];
        f.ExchangeGainLossM09 = ex[8]; f.ExchangeGainLossM10 = ex[9]; f.ExchangeGainLossM11 = ex[10]; f.ExchangeGainLossM12 = ex[11];

        f.InterestExpenseM01 = i[0]; f.InterestExpenseM02 = i[1]; f.InterestExpenseM03 = i[2]; f.InterestExpenseM04 = i[3];
        f.InterestExpenseM05 = i[4]; f.InterestExpenseM06 = i[5]; f.InterestExpenseM07 = i[6]; f.InterestExpenseM08 = i[7];
        f.InterestExpenseM09 = i[8]; f.InterestExpenseM10 = i[9]; f.InterestExpenseM11 = i[10]; f.InterestExpenseM12 = i[11];

        f.OtherExpensesM01 = d[0] + ex[0] + i[0];
        f.OtherExpensesM02 = d[1] + ex[1] + i[1];
        f.OtherExpensesM03 = d[2] + ex[2] + i[2];
        f.OtherExpensesM04 = d[3] + ex[3] + i[3];
        f.OtherExpensesM05 = d[4] + ex[4] + i[4];
        f.OtherExpensesM06 = d[5] + ex[5] + i[5];
        f.OtherExpensesM07 = d[6] + ex[6] + i[6];
        f.OtherExpensesM08 = d[7] + ex[7] + i[7];
        f.OtherExpensesM09 = d[8] + ex[8] + i[8];
        f.OtherExpensesM10 = d[9] + ex[9] + i[9];
        f.OtherExpensesM11 = d[10] + ex[10] + i[10];
        f.OtherExpensesM12 = d[11] + ex[11] + i[11];
    }
}
