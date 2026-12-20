using HammerBudget.Domain.Common;
using HammerBudget.Domain.Enums;

namespace HammerBudget.Domain.Entities;

public class ForecastChangeRequest
{
    public Guid Id { get; set; }
    public Guid ForecastId { get; set; }
    public int BaseVersion { get; set; }
    public ChangeRequestStatus Status { get; set; } = ChangeRequestStatus.PENDING;
    public string Reason { get; set; } = string.Empty;
    public string SubmittedBy { get; set; } = string.Empty;
    public DateTimeOffset SubmittedAtUtc { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewComments { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public AnnualForecast? Forecast { get; set; }
    public ICollection<ProposedLineChange> ProposedChanges { get; set; } = new List<ProposedLineChange>();
}

public class ProposedLineChange
{
    public Guid Id { get; set; }
    public Guid ChangeRequestId { get; set; }
    public Guid? ProjectId { get; set; }
    public string EntityScope { get; set; } = string.Empty;
    public string MetricKey { get; set; } = string.Empty;
    public int MonthIndex { get; set; }
    public decimal OldValue { get; set; }
    public decimal NewValue { get; set; }
    public decimal DeltaValue { get; set; }

    public ForecastChangeRequest? ChangeRequest { get; set; }
}

public class MonthlyClose
{
    public Guid Id { get; set; }
    public string CountryCode { get; set; } = string.Empty;
    public int FiscalYear { get; set; }
    public int MonthIndex { get; set; }
    public MonthlyCloseStatus Status { get; set; } = MonthlyCloseStatus.OPEN;
    public DateTimeOffset? LastErpSyncAtUtc { get; set; }
    public DateTimeOffset? LastQbSyncAtUtc { get; set; }
    public string? SubmittedBy { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewComments { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public Country? Country { get; set; }
    public ICollection<ActualsRecord> ActualsRecords { get; set; } = new List<ActualsRecord>();
    public ICollection<ReconciliationException> ReconciliationExceptions { get; set; } = new List<ReconciliationException>();
    public ICollection<PostCloseAdjustment> PostCloseAdjustments { get; set; } = new List<PostCloseAdjustment>();
}

public class ActualsRecord : IngestionTrackedEntity
{
    public Guid Id { get; set; }
    public Guid MonthlyCloseId { get; set; }
    public Guid? ProjectId { get; set; }
    public ActualsSourceSystem SourceSystem { get; set; }
    public string QbAccountCode { get; set; } = string.Empty;
    public FinancialMetricCategory MetricCategory { get; set; }
    public decimal AmountLocal { get; set; }
    public string? ExternalReference { get; set; }

    public MonthlyClose? MonthlyClose { get; set; }
    public Project? Project { get; set; }
}

public class ReconciliationException
{
    public Guid Id { get; set; }
    public Guid? MonthlyCloseId { get; set; }
    public Guid? IngestionBatchId { get; set; }
    public string CountryCode { get; set; } = string.Empty;
    public ExceptionSourceType SourceType { get; set; }
    public ExceptionSeverity Severity { get; set; } = ExceptionSeverity.WARNING;
    public ExceptionStatus Status { get; set; } = ExceptionStatus.OPEN;
    public string? ProjectCode { get; set; }
    public string? QbAccountCode { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal? SourceValue { get; set; }
    public decimal? TargetValue { get; set; }
    public string? ResolutionNote { get; set; }
    public string? ResolvedBy { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }

    public MonthlyClose? MonthlyClose { get; set; }
}

public class PostCloseAdjustment : IngestionTrackedEntity
{
    public Guid Id { get; set; }
    public Guid MonthlyCloseId { get; set; }
    public Guid? ProjectId { get; set; }
    public string QbAccountCode { get; set; } = string.Empty;
    public FinancialMetricCategory MetricCategory { get; set; }
    public decimal AmountDeltaLocal { get; set; }
    public string Reason { get; set; } = string.Empty;
    public PostCloseAdjustmentStatus Status { get; set; } = PostCloseAdjustmentStatus.PENDING;
    public string SubmittedBy { get; set; } = string.Empty;
    public DateTimeOffset SubmittedAtUtc { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewComments { get; set; }

    public MonthlyClose? MonthlyClose { get; set; }
}

public class ProjectTaxOverrideRequest
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string CountryCode { get; set; } = string.Empty;
    public decimal? RequestedVatRate { get; set; }
    public decimal? RequestedWhtRate { get; set; }
    public string Reason { get; set; } = string.Empty;
    public ChangeRequestStatus Status { get; set; } = ChangeRequestStatus.PENDING;
    public string SubmittedBy { get; set; } = string.Empty;
    public DateTimeOffset SubmittedAtUtc { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewComments { get; set; }

    public Project? Project { get; set; }
}
