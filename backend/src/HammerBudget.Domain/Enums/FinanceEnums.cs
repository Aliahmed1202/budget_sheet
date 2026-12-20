using System.Text.Json.Serialization;

namespace HammerBudget.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ForecastStatus
{
    DRAFT = 1,
    PENDING_MANAGER_APPROVAL = 2,
    SUBMITTED = 3,
    RETURNED = 4,
    APPROVED_LOCKED = 5
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DelegationRequestStatus
{
    PENDING = 1,
    APPROVED = 2,
    DECLINED = 3
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SalesInputMode
{
    ACTIVITY_DETAIL = 1,
    AVG_PRICE = 2
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DurationUnit
{
    DAYS = 1,
    MONTHS = 2
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ResourceAllocationType
{
    UNASSIGNED = 1,
    PROJECT = 2,
    GA = 3
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ProjectStatus
{
    ACTIVE = 1,
    INACTIVE = 2,
    CLOSED = 3
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ChangeRequestStatus
{
    PENDING = 1,
    APPROVED = 2,
    RETURNED = 3
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MonthlyCloseStatus
{
    OPEN = 1,
    SUBMITTED = 2,
    RETURNED = 3,
    APPROVED_LOCKED = 4
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ActualsSourceSystem
{
    ERP = 1,
    QUICKBOOKS = 2,
    CSV_FALLBACK = 3
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FinancialMetricCategory
{
    SALES = 1,
    COGS_RESOURCES = 2,
    COGS_SUBCO = 3,
    COGS_MATERIALS = 4,
    COGS_OTHER = 5,
    COGS_MISC = 6,
    GA = 7,
    OTHER_OPEX = 8
}

public enum QbAccountCategory
{
    RESOURCES = 1,
    SUBCO = 2,
    MATERIAL = 3,
    OTHERS = 4,
    MISC = 5,
    GA = 6
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ExceptionSeverity
{
    WARNING = 1,
    ERROR = 2
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ExceptionSourceType
{
    ERP_QB_MISMATCH = 1,
    INGESTION_CONFLICT = 2,
    VALIDATION_ERROR = 3
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ExceptionStatus
{
    OPEN = 1,
    RESOLVED = 2,
    REJECTED = 3
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PostCloseAdjustmentStatus
{
    PENDING = 1,
    APPROVED_NEXT_PERIOD = 2,
    REJECTED = 3
}
