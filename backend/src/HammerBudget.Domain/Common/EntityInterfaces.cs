using HammerBudget.Domain.Enums;

namespace HammerBudget.Domain.Common;

public interface IIngestionTracked
{
    DataSourceChannel Source { get; set; }
    string? SourceRef { get; set; }
    string? ImportedBy { get; set; }
    DateTimeOffset? ImportedAtUtc { get; set; }
}

public interface ISoftDeletable
{
    bool IsDeleted { get; set; }
    DateTimeOffset? DeletedAtUtc { get; set; }
    string? DeletedBy { get; set; }
}

public abstract class IngestionTrackedEntity : IIngestionTracked
{
    public DataSourceChannel Source { get; set; } = DataSourceChannel.MANUAL;
    public string? SourceRef { get; set; }
    public string? ImportedBy { get; set; }
    public DateTimeOffset? ImportedAtUtc { get; set; }
}
