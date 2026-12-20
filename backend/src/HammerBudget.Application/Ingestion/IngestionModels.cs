using HammerBudget.Domain.Enums;

namespace HammerBudget.Application.Ingestion;

public static class DatasetNames
{
    public const string Projects = "PROJECTS";
    public const string SalesSiteTypes = "SALES_SITE_TYPES";
    public const string HrStaff = "HR_STAFF";
    public const string Resources = "RESOURCES";
    public const string Subco = "SUBCO";
    public const string Material = "MATERIAL";
    public const string Others = "OTHERS";
    public const string Misc = "MISC";
    public const string CountryGa = "COUNTRY_GA";
    public const string Milestones = "MILESTONES";
    public const string CashFlow = "CASH_FLOW";
    public const string Actuals = "ACTUALS";
    public const string TaxFx = "TAX_FX";
    public const string QbMappings = "QB_MAPPINGS";
    public const string Users = "USERS";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Projects, SalesSiteTypes, HrStaff, Resources, Subco, Material, Others, Misc,
        CountryGa, Milestones, CashFlow, Actuals, TaxFx, QbMappings, Users
    };
}

public sealed record IngestionRowError(int RowNumber, string Field, string Severity, string Message);

public sealed record IngestionDryRunRequest(
    string CountryCode,
    int FiscalYear,
    string DatasetName,
    DataSourceChannel Channel,
    IngestionMode Mode,
    IReadOnlyList<Dictionary<string, string?>> Rows,
    string? SourceRef = null,
    string? FileName = null,
    string? FileHashSha256 = null);

public sealed record IngestionDryRunResult(
    Guid BatchId,
    string DatasetName,
    DataSourceChannel Channel,
    IngestionMode Mode,
    int TotalRows,
    int ValidRows,
    int WarningRows,
    int ErrorRows,
    bool IsDuplicateFile,
    IReadOnlyList<IngestionRowError> Errors);

public sealed record IngestionCommitRequest(bool CommitValidOnly = false);

public sealed record IngestionCommitResult(
    Guid BatchId,
    IngestionBatchStatus Status,
    int CreatedCount,
    int UpdatedCount,
    int RejectedCount);

public sealed record IngestionBatchDto(
    Guid Id,
    string CountryCode,
    int FiscalYear,
    string DatasetName,
    DataSourceChannel Channel,
    IngestionMode Mode,
    IngestionBatchStatus Status,
    string? FileName,
    string? FileHashSha256,
    int TotalRows,
    int ValidRows,
    int WarningRows,
    int ErrorRows,
    int CreatedCount,
    int UpdatedCount,
    string InitiatedBy,
    DateTimeOffset InitiatedAtUtc,
    DateTimeOffset? CommittedAtUtc,
    DateTimeOffset? RolledBackAtUtc);

public sealed record ConnectorDto(
    Guid Id,
    string CountryCode,
    ConnectorType ConnectorType,
    string Name,
    bool IsEnabled,
    string? BaseUrl,
    string? CronSchedule,
    ConnectorHealthStatus HealthStatus,
    DateTimeOffset? LastSyncAtUtc);

public sealed record SyncRunDto(
    Guid Id,
    Guid ConnectorId,
    string DatasetName,
    SyncTriggerType TriggerType,
    SyncRunStatus Status,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? EndedAtUtc,
    int RowsRead,
    int RowsCreated,
    int RowsUpdated,
    int RowsRejected,
    string? ErrorSummary,
    string TriggeredBy);

public sealed record PushIngestionRequest(
    string CountryCode,
    int FiscalYear,
    string DatasetName,
    IngestionMode Mode,
    IReadOnlyList<Dictionary<string, string?>> Rows,
    string? ExternalBatchRef = null);
