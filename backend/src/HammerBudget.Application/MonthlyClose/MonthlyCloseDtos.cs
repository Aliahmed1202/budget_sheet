using HammerBudget.Domain.Enums;

namespace HammerBudget.Application.MonthlyClose;

public sealed record ActualsRecordDto(
    Guid Id,
    Guid? ProjectId,
    string? ProjectCode,
    ActualsSourceSystem SourceSystem,
    string QbAccountCode,
    FinancialMetricCategory MetricCategory,
    decimal AmountLocal,
    string? ExternalReference,
    DataSourceChannel Source);

public sealed record UpsertActualsRecordInput(
    Guid? Id,
    Guid? ProjectId,
    ActualsSourceSystem SourceSystem,
    string QbAccountCode,
    FinancialMetricCategory MetricCategory,
    decimal AmountLocal,
    string? ExternalReference);

public sealed record SaveActualsRequest(
    IReadOnlyList<UpsertActualsRecordInput> Actuals);

public sealed record ReconciliationExceptionDto(
    Guid Id,
    ExceptionSourceType SourceType,
    ExceptionSeverity Severity,
    ExceptionStatus Status,
    string? ProjectCode,
    string? QbAccountCode,
    string Description,
    decimal? SourceValue,
    decimal? TargetValue,
    string? ResolutionNote,
    string? ResolvedBy,
    DateTimeOffset? ResolvedAtUtc,
    DateTimeOffset CreatedAtUtc);

public sealed record ResolveExceptionRequest(
    ExceptionStatus Status,
    string ResolutionNote);

public sealed record PostCloseAdjustmentDto(
    Guid Id,
    Guid? ProjectId,
    string? ProjectCode,
    string QbAccountCode,
    FinancialMetricCategory MetricCategory,
    decimal AmountDeltaLocal,
    string Reason,
    PostCloseAdjustmentStatus Status,
    string SubmittedBy,
    DateTimeOffset SubmittedAtUtc,
    string? ReviewedBy,
    DateTimeOffset? ReviewedAtUtc,
    string? ReviewComments);

public sealed record CreatePostCloseAdjustmentRequest(
    Guid? ProjectId,
    string QbAccountCode,
    FinancialMetricCategory MetricCategory,
    decimal AmountDeltaLocal,
    string Reason);

public sealed record MonthlyCloseVarianceRowDto(
    FinancialMetricCategory Category,
    decimal ForecastLocal,
    decimal ActualLocal,
    decimal VarianceLocal,
    decimal? VariancePct);

public sealed record MonthlyCloseProjectRefDto(
    Guid Id,
    string Code,
    string Name);

public sealed record MonthlyCloseWorkspaceDto(
    Guid Id,
    string CountryCode,
    string CountryName,
    string CurrencyCode,
    int FiscalYear,
    int MonthIndex,
    MonthlyCloseStatus Status,
    DateTimeOffset? LastErpSyncAtUtc,
    DateTimeOffset? LastQbSyncAtUtc,
    string? SubmittedBy,
    DateTimeOffset? SubmittedAtUtc,
    string? ReviewedBy,
    DateTimeOffset? ReviewedAtUtc,
    string? ReviewComments,
    int OpenErrorCount,
    int OpenWarningCount,
    IReadOnlyList<ActualsRecordDto> Actuals,
    IReadOnlyList<ReconciliationExceptionDto> Exceptions,
    IReadOnlyList<PostCloseAdjustmentDto> Adjustments,
    IReadOnlyList<MonthlyCloseVarianceRowDto> VarianceSummary,
    IReadOnlyList<MonthlyCloseProjectRefDto> Projects);
