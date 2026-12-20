using HammerBudget.Application.Finance;
using HammerBudget.Domain.Enums;

namespace HammerBudget.Application.Forecasts;

public sealed record TaxFxDto(decimal FxRateToUsd, decimal VatRate, decimal WhtRate);

public sealed record ProjectSummaryDto(
    Guid Id,
    string Code,
    string Customer,
    string Name,
    string Sector,
    string QbCostCenter,
    decimal PaymentTermsValue,
    DurationUnit PaymentTermsUnit,
    decimal OpeningAccruedRevenueLocal,
    decimal OpeningAccountsReceivableLocal,
    ProjectStatus Status,
    decimal? VatRateOverride = null,
    decimal? WhtRateOverride = null);

public sealed record SiteTypeDto(
    Guid Id,
    string TypeCode,
    string Description,
    decimal UnitPriceLocal,
    decimal[] MonthlyQty,
    DataSourceChannel Source);

public sealed record SubcoLineDto(
    Guid Id,
    string SiteTypeCode,
    string Description,
    decimal SubcoPct,
    decimal AvgCostLocal,
    DataSourceChannel Source);

public sealed record MaterialLineDto(
    Guid Id,
    string SiteTypeCode,
    string ItemDescription,
    decimal UnitsPerSite,
    decimal UnitCostLocal,
    DataSourceChannel Source);

public sealed record CogsOtherDetailDto(
    Guid Id,
    string Category,
    string ItemType,
    string Description,
    string QbAccountCode,
    string Unit,
    bool IsUsed,
    decimal UnitRateLocal,
    decimal[] MonthlyQty,
    DataSourceChannel Source);

public sealed record MiscLineDto(
    Guid Id,
    string Description,
    string QbAccountCode,
    decimal[] MonthlyAmountLocal,
    DataSourceChannel Source);

public sealed record MilestoneDto(
    Guid Id,
    int SlotOrder,
    decimal BillingPct,
    decimal DurationValue,
    DurationUnit DurationUnit);

public sealed record ForecastProjectLineDto(
    Guid Id,
    Guid ProjectId,
    SalesInputMode SalesInputMode,
    decimal AvgPriceLocal,
    decimal[] MonthlyActivityCountOverride,
    decimal PaymentTermsValue,
    DurationUnit PaymentTermsUnit,
    decimal[] AccruedInvoicingScheduleLocal,
    string? OpenAssumptions,
    List<SiteTypeDto> SiteTypes,
    List<SubcoLineDto> SubcoLines,
    List<MaterialLineDto> MaterialLines,
    List<CogsOtherDetailDto> CogsOtherDetails,
    List<MiscLineDto> MiscLines,
    List<MilestoneDto> Milestones);

public sealed record ResourceLineDto(
    Guid Id,
    ResourceAllocationType AllocationType,
    Guid? ProjectId,
    string EmployeeId,
    string FullName,
    string Position,
    int StartMonth,
    int EndMonth,
    decimal NetSalaryLocal,
    decimal SalaryTaxLocal,
    decimal SocInsEmpLocal,
    decimal SocInsCoLocal,
    decimal TrainingAmountLocal,
    int TrainingMonth,
    decimal CoursesAmountLocal,
    int CoursesMonth,
    DataSourceChannel Source);

public sealed record GaLineDto(
    Guid Id,
    string Department,
    string Category,
    string QbAccountCode,
    decimal[] MonthlyAmountLocal,
    DataSourceChannel Source);

public sealed record CashFlowInputDto(
    decimal OpeningCashLocal,
    decimal[] InvestingOutflowLocal,
    decimal[] FinanceInflowLocal,
    decimal[] FinanceOutflowLocal);

public sealed record OtherRevenueDto(
    decimal[] SalesLocal,
    decimal[] CogsLocal);

public sealed record OtherExpensesBreakdownDto(
    decimal[] DepreciationExpensesLocal,
    decimal[] ExchangeGainLossLocal,
    decimal[] InterestExpenseLocal);

public sealed record ForecastWorkspaceDto(
    Guid Id,
    string CountryCode,
    string CountryName,
    string CurrencyCode,
    int CurrencyDecimals,
    int FiscalYear,
    int Version,
    ForecastStatus Status,
    UserRole AssignedPreparerRole,
    DelegationRequestStatus? FinanceDelegationRequestStatus,
    string? FinanceDelegationRequestNote,
    string? ReviewComments,
    string RowVersionBase64,
    TaxFxDto TaxFx,
    IReadOnlyList<ProjectSummaryDto> Projects,
    IReadOnlyList<ForecastProjectLineDto> ProjectLines,
    IReadOnlyList<ResourceLineDto> ResourceLines,
    IReadOnlyList<GaLineDto> GaLines,
    CashFlowInputDto CashFlowInput,
    ForecastPnlResult PnlSummary,
    IReadOnlyDictionary<Guid, ProjectMetricsResult> ProjectMetricsByProjectId,
    IReadOnlyDictionary<Guid, ProjectInvoicingResult> ProjectInvoicingByProjectId,
    IReadOnlyList<MonthlyCashFlowRow> CashFlowRows,
    OtherRevenueDto? OtherRevenue = null,
    decimal[]? OtherExpensesLocal = null,
    OtherExpensesBreakdownDto? OtherExpensesBreakdown = null,
    IReadOnlyList<OpeningLiabilityLineDto>? OpeningLiabilityLines = null);

public sealed record OpeningLiabilityLineDto(
    Guid Id,
    string LiabilityType,
    string Description,
    string CounterpartyOrAccount,
    string QbAccountCode,
    decimal OpeningBalanceLocal,
    decimal[] MonthlyOutflowLocal,
    int SortOrder);

public sealed record ResourceAllocationUpdateDto(
    Guid ResourceId,
    ResourceAllocationType AllocationType,
    Guid? ProjectId);

public sealed record SaveForecastDraftRequest(
    string RowVersionBase64,
    IReadOnlyList<ForecastProjectLineDto> ProjectLines,
    IReadOnlyList<ResourceAllocationUpdateDto> ResourceAllocations,
    IReadOnlyList<GaLineDto> GaLines,
    CashFlowInputDto CashFlowInput,
    OtherRevenueDto? OtherRevenue = null,
    decimal[]? OtherExpensesLocal = null,
    OtherExpensesBreakdownDto? OtherExpensesBreakdown = null);

public sealed record AddProjectRequest(
    string Code,
    string Customer,
    string Name,
    string Sector,
    string QbCostCenter,
    decimal PaymentTermsValue,
    DurationUnit PaymentTermsUnit,
    decimal OpeningAccruedRevenueLocal,
    decimal OpeningAccountsReceivableLocal,
    decimal[]? AccruedInvoicingSchedule);

public sealed record DelegateForecastRequest(UserRole TargetRole);

public sealed record FinanceDelegationRequestDto(string? Note);

public sealed record RespondDelegationRequest(bool Approve, string? Note);

public sealed record ReviewDecisionRequest(bool Approve, string? Comments);

public sealed record ForecastAssignmentRowDto(
    Guid ForecastId,
    string CountryCode,
    string CountryName,
    int FiscalYear,
    ForecastStatus Status,
    UserRole AssignedPreparerRole);

public sealed record FinanceForecastAccessDto(
    bool HasAccess,
    UserRole AssignedPreparerRole,
    ForecastStatus Status);
