using HammerBudget.Domain.Enums;

namespace HammerBudget.Application.Analytics;

public sealed record CountryPortfolioRowDto(
    string CountryCode,
    string CountryName,
    string CurrencyCode,
    decimal FxRateToUsd,
    Guid? ForecastId,
    ForecastStatus? ForecastStatus,
    int ForecastVersion,
    decimal SalesLocal,
    decimal CogsLocal,
    decimal GrossProfitLocal,
    decimal GaLocal,
    decimal NetProfitLocal,
    decimal SalesUsd,
    decimal CogsUsd,
    decimal GrossProfitUsd,
    decimal GaUsd,
    decimal NetProfitUsd,
    decimal? GrossMarginPct,
    decimal? NetMarginPct,
    int PendingChangeRequests,
    int PendingMonthlyCloses,
    int OpenReconciliationErrors);

public sealed record BoardPortfolioDto(
    int FiscalYear,
    decimal TotalSalesUsd,
    decimal TotalCogsUsd,
    decimal TotalGrossProfitUsd,
    decimal TotalGaUsd,
    decimal TotalNetProfitUsd,
    decimal? ConsolidatedGrossMarginPct,
    decimal? ConsolidatedNetMarginPct,
    decimal[] MonthlySalesUsd,
    decimal[] MonthlyCogsUsd,
    decimal[] MonthlyGaUsd,
    decimal[] MonthlyNetProfitUsd,
    IReadOnlyList<CountryPortfolioRowDto> Countries);

public sealed record PendingForecastApprovalDto(
    Guid ForecastId,
    string CountryCode,
    string CountryName,
    string CurrencyCode,
    int FiscalYear,
    int Version,
    string? SubmittedBy,
    DateTimeOffset? SubmittedAtUtc,
    decimal SalesUsd,
    decimal NetProfitUsd);

public sealed record PendingChangeRequestApprovalDto(
    Guid ChangeRequestId,
    Guid ForecastId,
    string CountryCode,
    int FiscalYear,
    int BaseVersion,
    string Reason,
    string SubmittedBy,
    DateTimeOffset SubmittedAtUtc,
    int ChangeCount);

public sealed record PendingMonthlyCloseApprovalDto(
    Guid MonthlyCloseId,
    string CountryCode,
    string CountryName,
    int FiscalYear,
    int MonthIndex,
    string? SubmittedBy,
    DateTimeOffset? SubmittedAtUtc,
    int OpenErrorCount);

public sealed record PendingAdjustmentApprovalDto(
    Guid AdjustmentId,
    Guid MonthlyCloseId,
    string CountryCode,
    int FiscalYear,
    int MonthIndex,
    FinancialMetricCategory MetricCategory,
    string QbAccountCode,
    decimal AmountDeltaLocal,
    string Reason,
    string SubmittedBy,
    DateTimeOffset SubmittedAtUtc);

public sealed record BoardApprovalsQueueDto(
    int FiscalYear,
    IReadOnlyList<PendingForecastApprovalDto> Forecasts,
    IReadOnlyList<PendingChangeRequestApprovalDto> ChangeRequests,
    IReadOnlyList<PendingMonthlyCloseApprovalDto> MonthlyCloses,
    IReadOnlyList<PendingAdjustmentApprovalDto> Adjustments);

public sealed record AnalysisMonthlySeriesDto(
    int MonthIndex,
    string Label,
    decimal ForecastSales,
    decimal ActualSales,
    decimal ForecastCogs,
    decimal ActualCogs,
    decimal ForecastGa,
    decimal ActualGa,
    decimal ForecastNetProfit,
    decimal ActualNetProfit);

public sealed record AnalysisProjectRowDto(
    string CountryCode,
    string ProjectCode,
    string ProjectName,
    string Customer,
    string Sector,
    decimal Sales,
    decimal CogsAndMisc,
    decimal GrossProfit,
    decimal? GrossMarginPct,
    decimal ShareOfSalesPct);

public sealed record AnalysisGroupRowDto(
    string Name,
    int ProjectCount,
    decimal Sales,
    decimal CogsAndMisc,
    decimal GrossProfit,
    decimal? GrossMarginPct,
    decimal ShareOfSalesPct);

public sealed record AnalysisCostBucketsDto(
    decimal Resources,
    decimal Subco,
    decimal Materials,
    decimal Others,
    decimal Misc,
    decimal Ga);

public sealed record AnalysisWorkspaceDto(
    string CountryCode,
    string CountryName,
    string CurrencyCode,
    int FiscalYear,
    bool InUsd,
    decimal TotalForecastSales,
    decimal TotalActualSales,
    decimal TotalForecastCogs,
    decimal TotalActualCogs,
    decimal TotalForecastGa,
    decimal TotalActualGa,
    decimal TotalForecastNetProfit,
    decimal TotalActualNetProfit,
    IReadOnlyList<AnalysisMonthlySeriesDto> MonthlySeries,
    decimal TotalForecastGrossProfit = 0m,
    decimal TotalActualGrossProfit = 0m,
    decimal TotalForecastMisc = 0m,
    decimal OtherRevenueSales = 0m,
    decimal OtherRevenueCogs = 0m,
    decimal OtherRevenueGrossProfit = 0m,
    decimal CoreNetProfitExOtherRevenue = 0m,
    AnalysisCostBucketsDto? CostBuckets = null,
    IReadOnlyList<AnalysisProjectRowDto>? ProjectBreakdown = null,
    IReadOnlyList<AnalysisGroupRowDto>? SectorBreakdown = null,
    IReadOnlyList<AnalysisGroupRowDto>? CustomerBreakdown = null);
