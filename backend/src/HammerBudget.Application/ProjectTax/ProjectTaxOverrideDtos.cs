using HammerBudget.Domain.Enums;

namespace HammerBudget.Application.ProjectTax;

public sealed record ProjectTaxOverrideDto(
    Guid Id,
    Guid ProjectId,
    string ProjectCode,
    string ProjectName,
    string CountryCode,
    decimal? RequestedVatRate,
    decimal? RequestedWhtRate,
    string Reason,
    ChangeRequestStatus Status,
    string SubmittedBy,
    DateTimeOffset SubmittedAtUtc,
    string? ReviewedBy,
    DateTimeOffset? ReviewedAtUtc,
    string? ReviewComments);

public sealed record CreateProjectTaxOverrideRequest(
    Guid ProjectId,
    decimal? RequestedVatRate,
    decimal? RequestedWhtRate,
    string Reason);
