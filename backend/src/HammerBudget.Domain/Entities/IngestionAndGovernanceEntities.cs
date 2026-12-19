using HammerBudget.Domain.Enums;

namespace HammerBudget.Domain.Entities;

public class IngestionBatch
{
    public Guid Id { get; set; }
    public string CountryCode { get; set; } = string.Empty;
    public int FiscalYear { get; set; }
    public string DatasetName { get; set; } = string.Empty;
    public DataSourceChannel Channel { get; set; }
    public IngestionMode Mode { get; set; }
    public IngestionBatchStatus Status { get; set; }
    public string? FileName { get; set; }
    public string? FileHashSha256 { get; set; }
    public int TotalRows { get; set; }
    public int ValidRows { get; set; }
    public int WarningRows { get; set; }
    public int ErrorRows { get; set; }
    public int CreatedCount { get; set; }
    public int UpdatedCount { get; set; }
    public string? ErrorReportJson { get; set; }
    public string? RollbackSnapshotJson { get; set; }
    public string InitiatedBy { get; set; } = string.Empty;
    public DateTimeOffset InitiatedAtUtc { get; set; }
    public DateTimeOffset? CommittedAtUtc { get; set; }
    public DateTimeOffset? RolledBackAtUtc { get; set; }
    public string? RolledBackBy { get; set; }
}

public class IntegrationConnector
{
    public Guid Id { get; set; }
    public string CountryCode { get; set; } = string.Empty;
    public ConnectorType ConnectorType { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public string? BaseUrl { get; set; }
    public string? CronSchedule { get; set; }
    public string? EncryptedCredentials { get; set; }
    public string? FieldMappingProfileJson { get; set; }
    public string? PrecedenceOverride { get; set; }
    public ConnectorHealthStatus HealthStatus { get; set; } = ConnectorHealthStatus.UNCONFIGURED;
    public DateTimeOffset? LastSyncAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public Country? Country { get; set; }
    public ICollection<IntegrationSyncRun> SyncRuns { get; set; } = new List<IntegrationSyncRun>();
}

public class IntegrationSyncRun
{
    public Guid Id { get; set; }
    public Guid ConnectorId { get; set; }
    public string DatasetName { get; set; } = string.Empty;
    public SyncTriggerType TriggerType { get; set; }
    public SyncRunStatus Status { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? EndedAtUtc { get; set; }
    public int RowsRead { get; set; }
    public int RowsCreated { get; set; }
    public int RowsUpdated { get; set; }
    public int RowsRejected { get; set; }
    public string? ErrorSummary { get; set; }
    public string TriggeredBy { get; set; } = string.Empty;

    public IntegrationConnector? Connector { get; set; }
}

public class ApiClient
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string KeyPrefix { get; set; } = string.Empty;
    public string KeyHash { get; set; } = string.Empty;
    public string? HmacSecretEncrypted { get; set; }
    public string AllowedCountryCodesCsv { get; set; } = string.Empty;
    public string AllowedDatasetsCsv { get; set; } = string.Empty;
    public bool IsRevoked { get; set; }
    public DateTimeOffset? LastUsedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public class Notification
{
    public Guid Id { get; set; }
    public Guid? TargetUserId { get; set; }
    public UserRole? TargetRole { get; set; }
    public string? CountryCode { get; set; }
    public NotificationSeverity Severity { get; set; } = NotificationSeverity.INFO;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? LinkUrl { get; set; }
    public bool IsRead { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public class AuditEvent
{
    public Guid Id { get; set; }
    public long SequenceNumber { get; set; }
    public DateTimeOffset TimestampUtc { get; set; }
    public Guid? ActorId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string? ActorRole { get; set; }
    public string? CountryCode { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public string? CorrelationId { get; set; }
    public string PrevHash { get; set; } = string.Empty;
    public string Hash { get; set; } = string.Empty;
}
