using System.Globalization;
using HammerBudget.Application.Analytics;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Finance;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using MonthlyCloseEntity = HammerBudget.Domain.Entities.MonthlyClose;

namespace HammerBudget.Infrastructure.Analytics;

public sealed class AnalyticsService : IAnalyticsService
{
    private readonly AppDbContext _dbContext;
    private readonly ICurrentUserService _currentUser;
    private readonly IFinanceEngine _financeEngine;

    public AnalyticsService(
        AppDbContext dbContext,
        ICurrentUserService currentUser,
        IFinanceEngine financeEngine)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _financeEngine = financeEngine;
    }

    public async Task<AuthResult<BoardPortfolioDto>> GetBoardPortfolioAsync(
        int fiscalYear,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role is not (UserRole.HIGH_BOARD or UserRole.SYSTEM_ADMIN))
        {
            return AuthResult<BoardPortfolioDto>.Fail(403, "Only High Board or System Admin can view the consolidated portfolio.");
        }

        List<Country> countries = await _dbContext.Countries
            .AsNoTracking()
            .Include(c => c.TaxFxRates)
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken);

        List<AnnualForecast> forecasts = await LoadForecastsAsync(null, fiscalYear, cancellationToken);
        Dictionary<string, AnnualForecast> forecastByCountry = forecasts.ToDictionary(f => f.CountryCode, StringComparer.OrdinalIgnoreCase);

        Dictionary<Guid, int> pendingCrCounts = await _dbContext.ForecastChangeRequests
            .AsNoTracking()
            .Where(cr => cr.Status == ChangeRequestStatus.PENDING)
            .GroupBy(cr => cr.ForecastId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

        List<MonthlyCloseEntity> closes = await _dbContext.MonthlyCloses
            .AsNoTracking()
            .Include(m => m.ReconciliationExceptions)
            .Where(m => m.FiscalYear == fiscalYear)
            .ToListAsync(cancellationToken);

        decimal[] monthlySalesUsd = new decimal[12];
        decimal[] monthlyCogsUsd = new decimal[12];
        decimal[] monthlyGaUsd = new decimal[12];
        decimal[] monthlyNetProfitUsd = new decimal[12];
        List<CountryPortfolioRowDto> rows = new();

        foreach (Country c in countries)
        {
            decimal fx = c.TaxFxRates.FirstOrDefault(r => r.FiscalYear == fiscalYear)?.FxRateToUsd ?? 1m;
            if (fx <= 0m) fx = 1m;

            forecastByCountry.TryGetValue(c.CountryCode, out AnnualForecast? fc);
            ForecastPnlResult? localPnl = fc is not null ? _financeEngine.ComputeForecastPnl(fc, 1m) : null;
            ForecastPnlResult? usdPnl = fc is not null ? _financeEngine.ComputeForecastPnl(fc, fx) : null;

            if (usdPnl is not null)
            {
                for (int m = 0; m < 12; m++)
                {
                    monthlySalesUsd[m] += usdPnl.MonthlySales[m];
                    monthlyCogsUsd[m] += usdPnl.MonthlyTotalCogs[m];
                    monthlyGaUsd[m] += usdPnl.MonthlyGa[m];
                    monthlyNetProfitUsd[m] += usdPnl.MonthlyNetProfit[m];
                }
            }

            List<MonthlyCloseEntity> countryCloses = closes.Where(m => m.CountryCode == c.CountryCode).ToList();
            int pendingCloses = countryCloses.Count(m => m.Status == MonthlyCloseStatus.SUBMITTED);
            int openErrors = countryCloses.Sum(m => m.ReconciliationExceptions.Count(e => e.Status == ExceptionStatus.OPEN && e.Severity == ExceptionSeverity.ERROR));
            int pendingCrs = fc is not null && pendingCrCounts.TryGetValue(fc.Id, out int crCnt) ? crCnt : 0;

            rows.Add(new CountryPortfolioRowDto(
                c.CountryCode,
                c.Name,
                c.CurrencyCode,
                fx,
                fc?.Id,
                fc?.Status,
                fc?.Version ?? 0,
                localPnl?.TotalSales ?? 0m,
                localPnl?.TotalCogs ?? 0m,
                localPnl?.TotalGrossProfit ?? 0m,
                localPnl?.TotalGa ?? 0m,
                localPnl?.TotalNetProfit ?? 0m,
                usdPnl?.TotalSales ?? 0m,
                usdPnl?.TotalCogs ?? 0m,
                usdPnl?.TotalGrossProfit ?? 0m,
                usdPnl?.TotalGa ?? 0m,
                usdPnl?.TotalNetProfit ?? 0m,
                usdPnl?.GrossMarginPct,
                usdPnl?.NetProfitMarginPct,
                pendingCrs,
                pendingCloses,
                openErrors));
        }

        decimal totalSalesUsd = rows.Sum(r => r.SalesUsd);
        decimal totalCogsUsd = rows.Sum(r => r.CogsUsd);
        decimal totalGpUsd = rows.Sum(r => r.GrossProfitUsd);
        decimal totalGaUsd = rows.Sum(r => r.GaUsd);
        decimal totalNetUsd = rows.Sum(r => r.NetProfitUsd);

        return AuthResult<BoardPortfolioDto>.Ok(new BoardPortfolioDto(
            fiscalYear,
            totalSalesUsd,
            totalCogsUsd,
            totalGpUsd,
            totalGaUsd,
            totalNetUsd,
            totalSalesUsd != 0m ? totalGpUsd / totalSalesUsd : null,
            totalSalesUsd != 0m ? totalNetUsd / totalSalesUsd : null,
            monthlySalesUsd,
            monthlyCogsUsd,
            monthlyGaUsd,
            monthlyNetProfitUsd,
            rows));
    }

    public async Task<AuthResult<BoardApprovalsQueueDto>> GetApprovalsQueueAsync(
        int fiscalYear,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.HIGH_BOARD)
        {
            return AuthResult<BoardApprovalsQueueDto>.Fail(403, "Only High Board can access the approvals queue.");
        }

        List<AnnualForecast> submittedForecasts = await LoadForecastsAsync(null, fiscalYear, cancellationToken);
        submittedForecasts = submittedForecasts.Where(f => f.Status == ForecastStatus.SUBMITTED).ToList();

        Dictionary<string, decimal> fxMap = (await _dbContext.CountryTaxFxRates
            .AsNoTracking()
            .Where(r => r.FiscalYear == fiscalYear)
            .ToListAsync(cancellationToken))
            .ToDictionary(r => r.CountryCode, r => r.FxRateToUsd > 0m ? r.FxRateToUsd : 1m, StringComparer.OrdinalIgnoreCase);

        List<PendingForecastApprovalDto> forecastDtos = submittedForecasts.Select(f =>
        {
            decimal fx = fxMap.GetValueOrDefault(f.CountryCode, 1m);
            ForecastPnlResult pnl = _financeEngine.ComputeForecastPnl(f, fx);
            return new PendingForecastApprovalDto(
                f.Id,
                f.CountryCode,
                f.Country?.Name ?? f.CountryCode,
                f.Country?.CurrencyCode ?? "XOF",
                f.FiscalYear,
                f.Version,
                f.SubmittedBy,
                f.SubmittedAtUtc,
                pnl.TotalSales,
                pnl.TotalNetProfit);
        }).ToList();

        List<PendingChangeRequestApprovalDto> crDtos = await _dbContext.ForecastChangeRequests
            .AsNoTracking()
            .Include(cr => cr.Forecast)
            .Include(cr => cr.ProposedChanges)
            .Where(cr => cr.Status == ChangeRequestStatus.PENDING && cr.Forecast != null && cr.Forecast.FiscalYear == fiscalYear)
            .OrderByDescending(cr => cr.SubmittedAtUtc)
            .Select(cr => new PendingChangeRequestApprovalDto(
                cr.Id,
                cr.ForecastId,
                cr.Forecast!.CountryCode,
                cr.Forecast.FiscalYear,
                cr.BaseVersion,
                cr.Reason,
                cr.SubmittedBy,
                cr.SubmittedAtUtc,
                cr.ProposedChanges.Count))
            .ToListAsync(cancellationToken);

        List<PendingMonthlyCloseApprovalDto> closeDtos = await _dbContext.MonthlyCloses
            .AsNoTracking()
            .Include(m => m.Country)
            .Include(m => m.ReconciliationExceptions)
            .Where(m => m.Status == MonthlyCloseStatus.SUBMITTED && m.FiscalYear == fiscalYear)
            .OrderBy(m => m.CountryCode)
            .ThenBy(m => m.MonthIndex)
            .Select(m => new PendingMonthlyCloseApprovalDto(
                m.Id,
                m.CountryCode,
                m.Country != null ? m.Country.Name : m.CountryCode,
                m.FiscalYear,
                m.MonthIndex,
                m.SubmittedBy,
                m.SubmittedAtUtc,
                m.ReconciliationExceptions.Count(e => e.Status == ExceptionStatus.OPEN && e.Severity == ExceptionSeverity.ERROR)))
            .ToListAsync(cancellationToken);

        List<PendingAdjustmentApprovalDto> adjDtos = await _dbContext.PostCloseAdjustments
            .AsNoTracking()
            .Include(a => a.MonthlyClose)
            .Where(a => a.Status == PostCloseAdjustmentStatus.PENDING && a.MonthlyClose != null && a.MonthlyClose.FiscalYear == fiscalYear)
            .OrderByDescending(a => a.SubmittedAtUtc)
            .Select(a => new PendingAdjustmentApprovalDto(
                a.Id,
                a.MonthlyCloseId,
                a.MonthlyClose!.CountryCode,
                a.MonthlyClose.FiscalYear,
                a.MonthlyClose.MonthIndex,
                a.MetricCategory,
                a.QbAccountCode,
                a.AmountDeltaLocal,
                a.Reason,
                a.SubmittedBy,
                a.SubmittedAtUtc))
            .ToListAsync(cancellationToken);

        return AuthResult<BoardApprovalsQueueDto>.Ok(new BoardApprovalsQueueDto(
            fiscalYear,
            forecastDtos,
            crDtos,
            closeDtos,
            adjDtos));
    }

    public async Task<AuthResult<AnalysisWorkspaceDto>> GetFinancialAnalysisAsync(
        string countryCode,
        int fiscalYear,
        bool inUsd,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role == UserRole.COUNTRY_HR)
        {
            return AuthResult<AnalysisWorkspaceDto>.Fail(403, "Country HR does not have access to the Financial Analysis Center.");
        }

        string cc = string.IsNullOrWhiteSpace(countryCode) ? "ALL" : countryCode.Trim().ToUpperInvariant();
        if (string.Equals(cc, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            if (!_currentUser.IsGlobalScope)
            {
                return AuthResult<AnalysisWorkspaceDto>.Fail(403, "Only global roles can view consolidated ALL-country analysis (BR-01).");
            }
            inUsd = true;
        }
        else if (!IsCountryAllowed(cc))
        {
            return AuthResult<AnalysisWorkspaceDto>.Fail(403, $"Forbidden: cannot access Financial Analysis for '{cc}' (BR-01).");
        }

        string? filterCountry = string.Equals(cc, "ALL", StringComparison.OrdinalIgnoreCase) ? null : cc;
        List<Country> countries = await _dbContext.Countries
            .AsNoTracking()
            .Include(c => c.TaxFxRates)
            .Where(c => c.IsActive && (filterCountry == null || c.CountryCode == filterCountry))
            .ToListAsync(cancellationToken);

        if (filterCountry is not null && countries.Count == 0)
        {
            return AuthResult<AnalysisWorkspaceDto>.Fail(404, $"Country '{cc}' not found.");
        }

        List<AnnualForecast> forecasts = await LoadForecastsAsync(filterCountry, fiscalYear, cancellationToken);
        List<Project> allProjects = await _dbContext.Projects
            .AsNoTracking()
            .Where(p => !p.IsDeleted && (filterCountry == null || p.CountryCode == filterCountry))
            .ToListAsync(cancellationToken);
        Dictionary<Guid, Project> projectById = allProjects.ToDictionary(p => p.Id);

        List<MonthlyCloseEntity> closes = await _dbContext.MonthlyCloses
            .AsNoTracking()
            .Include(m => m.ActualsRecords)
            .Where(m => m.FiscalYear == fiscalYear && (filterCountry == null || m.CountryCode == filterCountry))
            .ToListAsync(cancellationToken);

        decimal[] fcSales = new decimal[12];
        decimal[] fcCogs = new decimal[12];
        decimal[] fcMisc = new decimal[12];
        decimal[] fcGa = new decimal[12];
        decimal[] fcNet = new decimal[12];
        decimal[] actSales = new decimal[12];
        decimal[] actCogs = new decimal[12];
        decimal[] actGa = new decimal[12];
        decimal[] actNet = new decimal[12];

        decimal bucketResources = 0m;
        decimal bucketSubco = 0m;
        decimal bucketMaterials = 0m;
        decimal bucketOthers = 0m;
        decimal bucketMisc = 0m;
        decimal otherRevSales = 0m;
        decimal otherRevCogs = 0m;

        var rawProjectRows = new List<(string CountryCode, string Code, string Name, string Customer, string Sector, decimal Sales, decimal CogsAndMisc)>();

        foreach (Country c in countries)
        {
            decimal fx = c.TaxFxRates.FirstOrDefault(r => r.FiscalYear == fiscalYear)?.FxRateToUsd ?? 1m;
            if (fx <= 0m) fx = 1m;
            decimal divisor = inUsd ? fx : 1m;

            AnnualForecast? fc = forecasts.FirstOrDefault(f => f.CountryCode == c.CountryCode);
            if (fc is not null)
            {
                ForecastPnlResult pnl = _financeEngine.ComputeForecastPnl(fc, divisor);
                for (int m = 0; m < 12; m++)
                {
                    fcSales[m] += pnl.MonthlySales[m];
                    fcCogs[m] += pnl.MonthlyTotalCogs[m];
                    fcMisc[m] += pnl.MonthlyMisc[m];
                    fcGa[m] += pnl.MonthlyGa[m];
                    fcNet[m] += pnl.MonthlyNetProfit[m];
                }

                bucketResources += pnl.TotalCogsResources;
                bucketSubco += pnl.TotalCogsSubco;
                bucketMaterials += pnl.TotalCogsMaterials;
                bucketOthers += pnl.TotalCogsOther;
                bucketMisc += pnl.TotalMisc;

                decimal cOtherSales = (
                    fc.OtherRevenueSalesM01 + fc.OtherRevenueSalesM02 + fc.OtherRevenueSalesM03 +
                    fc.OtherRevenueSalesM04 + fc.OtherRevenueSalesM05 + fc.OtherRevenueSalesM06 +
                    fc.OtherRevenueSalesM07 + fc.OtherRevenueSalesM08 + fc.OtherRevenueSalesM09 +
                    fc.OtherRevenueSalesM10 + fc.OtherRevenueSalesM11 + fc.OtherRevenueSalesM12) / divisor;
                decimal cOtherCogs = (
                    fc.OtherRevenueCogsM01 + fc.OtherRevenueCogsM02 + fc.OtherRevenueCogsM03 +
                    fc.OtherRevenueCogsM04 + fc.OtherRevenueCogsM05 + fc.OtherRevenueCogsM06 +
                    fc.OtherRevenueCogsM07 + fc.OtherRevenueCogsM08 + fc.OtherRevenueCogsM09 +
                    fc.OtherRevenueCogsM10 + fc.OtherRevenueCogsM11 + fc.OtherRevenueCogsM12) / divisor;
                otherRevSales += cOtherSales;
                otherRevCogs += cOtherCogs;

                var (resByProject, _) = _financeEngine.ComputeResourcesRollup(fc.ResourceLines);
                foreach (var pl in fc.ProjectLines)
                {
                    if (!projectById.TryGetValue(pl.ProjectId, out var proj)) continue;
                    decimal[] resArr = resByProject.TryGetValue(pl.ProjectId, out var arr) ? arr : new decimal[12];
                    ProjectMetricsResult pm = _financeEngine.ComputeProjectMetrics(pl, 0m, resArr);
                    decimal pSales = pm.SalesLocal.Sum() / divisor;
                    decimal pCogsMisc = pm.TotalDirectCogsAndMiscLocal.Sum() / divisor;
                    rawProjectRows.Add((
                        c.CountryCode,
                        proj.Code,
                        proj.Name,
                        string.IsNullOrWhiteSpace(proj.Customer) ? "Unassigned" : proj.Customer.Trim(),
                        string.IsNullOrWhiteSpace(proj.Sector) ? "Other" : proj.Sector.Trim(),
                        pSales,
                        pCogsMisc));
                }
            }

            foreach (MonthlyCloseEntity mc in closes.Where(m => m.CountryCode == c.CountryCode))
            {
                int idx = mc.MonthIndex - 1;
                if (idx < 0 || idx > 11) continue;

                decimal s = SumActualCategory(mc.ActualsRecords, FinancialMetricCategory.SALES) / divisor;
                decimal cogs = (
                    SumActualCategory(mc.ActualsRecords, FinancialMetricCategory.COGS_RESOURCES) +
                    SumActualCategory(mc.ActualsRecords, FinancialMetricCategory.COGS_SUBCO) +
                    SumActualCategory(mc.ActualsRecords, FinancialMetricCategory.COGS_MATERIALS) +
                    SumActualCategory(mc.ActualsRecords, FinancialMetricCategory.COGS_OTHER) +
                    SumActualCategory(mc.ActualsRecords, FinancialMetricCategory.COGS_MISC)) / divisor;
                decimal ga = SumActualCategory(mc.ActualsRecords, FinancialMetricCategory.GA) / divisor;
                decimal opex = SumActualCategory(mc.ActualsRecords, FinancialMetricCategory.OTHER_OPEX) / divisor;

                actSales[idx] += s;
                actCogs[idx] += cogs;
                actGa[idx] += ga;
                actNet[idx] += (s - cogs - ga - opex);
            }
        }

        List<AnalysisMonthlySeriesDto> series = new(12);
        for (int m = 0; m < 12; m++)
        {
            series.Add(new AnalysisMonthlySeriesDto(
                m + 1,
                CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedMonthName(m + 1),
                fcSales[m],
                actSales[m],
                fcCogs[m],
                actCogs[m],
                fcGa[m],
                actGa[m],
                fcNet[m],
                actNet[m]));
        }

        decimal totalFcSales = fcSales.Sum();
        decimal totalFcCogs = fcCogs.Sum();
        decimal totalFcMisc = fcMisc.Sum();
        decimal totalFcGa = fcGa.Sum();
        decimal totalFcNet = fcNet.Sum();
        decimal totalFcGp = totalFcSales - totalFcCogs - totalFcMisc;
        decimal totalActSales = actSales.Sum();
        decimal totalActCogs = actCogs.Sum();
        decimal totalActGp = totalActSales - totalActCogs;
        decimal otherRevGp = otherRevSales - otherRevCogs;
        decimal coreNetExOther = totalFcNet - otherRevGp;

        List<AnalysisProjectRowDto> projectBreakdown = rawProjectRows
            .Select(r =>
            {
                decimal gp = r.Sales - r.CogsAndMisc;
                return new AnalysisProjectRowDto(
                    r.CountryCode,
                    r.Code,
                    r.Name,
                    r.Customer,
                    r.Sector,
                    r.Sales,
                    r.CogsAndMisc,
                    gp,
                    r.Sales > 0m ? (gp / r.Sales) * 100m : null,
                    totalFcSales > 0m ? (r.Sales / totalFcSales) * 100m : 0m);
            })
            .OrderBy(r => r.CountryCode, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.ProjectCode, NaturalStringComparer.Instance)
            .ToList();

        List<AnalysisGroupRowDto> sectorBreakdown = rawProjectRows
            .GroupBy(r => r.Sector, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                decimal s = g.Sum(x => x.Sales);
                decimal c = g.Sum(x => x.CogsAndMisc);
                decimal gp = s - c;
                return new AnalysisGroupRowDto(
                    g.First().Sector,
                    g.Count(),
                    s,
                    c,
                    gp,
                    s > 0m ? (gp / s) * 100m : null,
                    totalFcSales > 0m ? (s / totalFcSales) * 100m : 0m);
            })
            .OrderByDescending(g => g.Sales)
            .ToList();

        List<AnalysisGroupRowDto> customerBreakdown = rawProjectRows
            .GroupBy(r => r.Customer, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                decimal s = g.Sum(x => x.Sales);
                decimal c = g.Sum(x => x.CogsAndMisc);
                decimal gp = s - c;
                return new AnalysisGroupRowDto(
                    g.First().Customer,
                    g.Count(),
                    s,
                    c,
                    gp,
                    s > 0m ? (gp / s) * 100m : null,
                    totalFcSales > 0m ? (s / totalFcSales) * 100m : 0m);
            })
            .OrderByDescending(g => g.Sales)
            .ToList();

        Country? single = filterCountry is not null ? countries.FirstOrDefault() : null;
        return AuthResult<AnalysisWorkspaceDto>.Ok(new AnalysisWorkspaceDto(
            cc,
            single?.Name ?? "All Countries (Consolidated)",
            inUsd ? "USD" : (single?.CurrencyCode ?? "USD"),
            fiscalYear,
            inUsd,
            totalFcSales,
            totalActSales,
            totalFcCogs,
            totalActCogs,
            totalFcGa,
            actGa.Sum(),
            totalFcNet,
            actNet.Sum(),
            series,
            totalFcGp,
            totalActGp,
            totalFcMisc,
            otherRevSales,
            otherRevCogs,
            otherRevGp,
            coreNetExOther,
            new AnalysisCostBucketsDto(bucketResources, bucketSubco, bucketMaterials, bucketOthers, bucketMisc, totalFcGa),
            projectBreakdown,
            sectorBreakdown,
            customerBreakdown));
    }

    private static decimal SumActualCategory(IEnumerable<ActualsRecord> records, FinancialMetricCategory category)
    {
        List<ActualsRecord> catRows = records.Where(r => r.MetricCategory == category).ToList();
        if (catRows.Count == 0) return 0m;
        return catRows.Any(r => r.SourceSystem == ActualsSourceSystem.ERP)
            ? catRows.Where(r => r.SourceSystem == ActualsSourceSystem.ERP).Sum(r => r.AmountLocal)
            : catRows.Sum(r => r.AmountLocal);
    }

    private Task<List<AnnualForecast>> LoadForecastsAsync(
        string? countryCode,
        int fiscalYear,
        CancellationToken cancellationToken) =>
        _dbContext.AnnualForecasts
            .AsNoTracking()
            .AsSplitQuery()
            .Include(f => f.Country)
            .Include(f => f.ProjectLines).ThenInclude(pl => pl.SiteTypes)
            .Include(f => f.ProjectLines).ThenInclude(pl => pl.SubcoLines)
            .Include(f => f.ProjectLines).ThenInclude(pl => pl.MaterialLines)
            .Include(f => f.ProjectLines).ThenInclude(pl => pl.CogsOtherDetails)
            .Include(f => f.ProjectLines).ThenInclude(pl => pl.MiscLines)
            .Include(f => f.ProjectLines).ThenInclude(pl => pl.Milestones)
            .Include(f => f.ResourceLines)
            .Include(f => f.GaLines)
            .Where(f => f.FiscalYear == fiscalYear && (countryCode == null || f.CountryCode == countryCode))
            .ToListAsync(cancellationToken);

    private bool IsCountryAllowed(string countryCode) =>
        _currentUser.IsGlobalScope ||
        string.Equals(_currentUser.CountryCode, countryCode, StringComparison.OrdinalIgnoreCase);
}
