using HammerBudget.Domain.Enums;

namespace HammerBudget.Application.Finance;

public sealed record ProjectMetricsResult(
    decimal[] Activities,
    decimal[] SalesLocal,
    decimal[] SalesInclVatLocal,
    decimal?[] AvgPriceLocal,
    decimal[] CogsResourcesLocal,
    decimal[] CogsSubcoLocal,
    decimal[] CogsMaterialsLocal,
    decimal[] CogsOtherLocal,
    decimal[] TotalCogsLocal,
    decimal[] MiscLocal,
    decimal[] TotalDirectCogsAndMiscLocal,
    decimal[] GrossProfitLocal,
    decimal?[] GrossMarginPct,
    IReadOnlyDictionary<string, decimal[]> Qb51Breakdown);

public sealed record ForecastPnlResult(
    decimal[] MonthlySales,
    decimal[] MonthlyActivities,
    decimal[] MonthlyCogsResources,
    decimal[] MonthlyCogsSubco,
    decimal[] MonthlyCogsMaterials,
    decimal[] MonthlyCogsOther,
    decimal[] MonthlyTotalCogs,
    decimal[] MonthlyGrossProfit,
    decimal[] MonthlyGa,
    decimal[] MonthlyMisc,
    decimal[] MonthlyNetProfit,
    decimal TotalSales,
    decimal TotalActivities,
    decimal? AvgPrice,
    decimal TotalCogsResources,
    decimal TotalCogsSubco,
    decimal TotalCogsMaterials,
    decimal TotalCogsOther,
    decimal TotalCogs,
    decimal? CogsPctOfSales,
    decimal TotalGrossProfit,
    decimal? GrossMarginPct,
    decimal TotalGa,
    decimal? GaPctOfSales,
    decimal TotalMisc,
    decimal TotalNetProfit,
    decimal? NetProfitMarginPct);

public sealed record MilestoneInvoicingBreakdown(
    int SlotOrder,
    decimal BillingPct,
    decimal DurationValue,
    DurationUnit DurationUnit,
    decimal[] MonthlyInvoicingLocal,
    decimal TotalInvoicedLocal);

public sealed record ProjectInvoicingResult(
    IReadOnlyList<MilestoneInvoicingBreakdown> ByMilestone,
    decimal[] SalesInvoicingLocal,
    decimal[] AccruedInvoicingLocal,
    decimal[] TotalInvoicingBeforeVatLocal,
    decimal[] ArInclVatLocal,
    decimal[] WhtPayableLocal,
    decimal[] CashInflowLocal,
    decimal TotalSalesLocal,
    decimal TotalInvoicedInYearLocal,
    decimal CarriedToAccruedLocal);

public sealed record MonthlyCashFlowRow(
    int MonthIndex,
    decimal InvoicingBeforeVat,
    decimal VatAmount,
    decimal InvoicingAfterVat,
    decimal WhtPayable,
    decimal AccruedRevenueBalance,
    decimal AccountsReceivableBalance,
    decimal OpeningCash,
    decimal OperatingInflow,
    decimal OperatingOutflow,
    decimal NetOperatingCashFlow,
    decimal FinancingCashFlow,
    decimal InvestingCashFlow,
    decimal NetCashFlow,
    decimal ClosingCash);

public sealed record VarianceRow(
    decimal ForecastAmount,
    decimal ActualAmount,
    decimal VarianceAmount,
    decimal? VariancePct);
