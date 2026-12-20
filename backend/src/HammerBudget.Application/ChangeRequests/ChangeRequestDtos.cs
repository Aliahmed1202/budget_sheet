using HammerBudget.Domain.Enums;

namespace HammerBudget.Application.ChangeRequests;

public sealed record ProposedLineChangeDto(
    Guid Id,
    Guid? ProjectId,
    string EntityScope,
    string MetricKey,
    int MonthIndex,
    decimal OldValue,
    decimal NewValue,
    decimal DeltaValue);

public sealed record ChangeRequestDto(
    Guid Id,
    Guid ForecastId,
    string CountryCode,
    int FiscalYear,
    int BaseVersion,
    ChangeRequestStatus Status,
    string Reason,
    string SubmittedBy,
    DateTimeOffset SubmittedAtUtc,
    string? ReviewedBy,
    DateTimeOffset? ReviewedAtUtc,
    string? ReviewComments,
    IReadOnlyList<ProposedLineChangeDto> ProposedChanges);

public sealed record ProposedLineChangeInput(
    Guid? ProjectId,
    string EntityScope,
    string MetricKey,
    int MonthIndex,
    decimal OldValue,
    decimal NewValue);

public sealed record CreateChangeRequestDto(
    Guid ForecastId,
    string Reason,
    IReadOnlyList<ProposedLineChangeInput> ProposedChanges);

public sealed record ForecastVersionDto(
    Guid Id,
    Guid ForecastId,
    int Version,
    ForecastStatus Status,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc,
    decimal SalesLocal,
    decimal EbitdaLocal,
    decimal NetProfitLocal);
