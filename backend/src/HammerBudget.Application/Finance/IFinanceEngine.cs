using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;

namespace HammerBudget.Application.Finance;

public interface IFinanceEngine
{
    decimal[] ComputeResourceLineMonthlyCost(ForecastResourceLine resource);
    (Dictionary<Guid, decimal[]> ByProject, decimal[] GaMonthly) ComputeResourcesRollup(IEnumerable<ForecastResourceLine> resourceLines);
    decimal[] ComputeSubcoLineMonthlyCost(ForecastProjectLine line, ForecastSubcoLine subco);
    decimal[] ComputeMaterialLineMonthlyCost(ForecastProjectLine line, ForecastMaterialLine material);
    ProjectMetricsResult ComputeProjectMetrics(ForecastProjectLine line, decimal vatRate, decimal[]? resourceMonthlyOverride = null, IEnumerable<ForecastResourceLine>? projectResources = null);
    ForecastPnlResult ComputeForecastPnl(AnnualForecast forecast, decimal fxDivisor = 1m, ISet<Guid>? filterProjectIds = null);
    decimal DurationToExactMonths(decimal value, DurationUnit unit);
    ProjectInvoicingResult ComputeProjectBillingAndCashInflow(ForecastProjectLine line, Project project, decimal vatRate, decimal whtRate);
    IReadOnlyList<MonthlyCashFlowRow> ComputeCountryCashFlow(AnnualForecast forecast, CountryTaxFxRate taxFx, IReadOnlyList<Project> projects, decimal fxDivisor = 1m);
    VarianceRow ComputeActualVsForecastVariance(decimal forecastAmount, decimal actualAmount);
    bool ValidateMilestonesSumTo100(IEnumerable<ForecastMilestone> milestones);
}
