using System.Text.Json.Serialization;

namespace HammerBudget.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DataSourceChannel
{
    MANUAL = 1,
    EXCEL = 2,
    INTEGRATION = 3
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum IngestionMode
{
    APPEND = 1,
    REPLACE = 2,
    UPSERT = 3
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum IngestionBatchStatus
{
    DRY_RUN = 1,
    COMMITTED = 2,
    PARTIAL = 3,
    FAILED = 4,
    ROLLED_BACK = 5
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ConnectorType
{
    QUICKBOOKS = 1,
    ERP = 2,
    ENTRA_ID = 3,
    REST_CSV = 4,
    SFTP_CSV = 5,
    WEBHOOK_PUSH = 6
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ConnectorHealthStatus
{
    HEALTHY = 1,
    WARNING = 2,
    OFFLINE = 3,
    UNCONFIGURED = 4
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SyncTriggerType
{
    SCHEDULED = 1,
    MANUAL = 2,
    WEBHOOK = 3
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SyncRunStatus
{
    RUNNING = 1,
    SUCCEEDED = 2,
    PARTIAL = 3,
    FAILED = 4,
    DEAD_LETTER = 5
}

public enum NotificationSeverity
{
    INFO = 1,
    WARNING = 2,
    ACTION_REQUIRED = 3
}
