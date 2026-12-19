using HammerBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HammerBudget.Infrastructure.Persistence.Configurations;

public class IngestionBatchConfiguration : IEntityTypeConfiguration<IngestionBatch>
{
    public void Configure(EntityTypeBuilder<IngestionBatch> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CountryCode).HasMaxLength(8).IsRequired();
        builder.Property(x => x.DatasetName).HasMaxLength(64).IsRequired();
        builder.Property(x => x.FileName).HasMaxLength(260);
        builder.Property(x => x.FileHashSha256).HasMaxLength(64);
        builder.Property(x => x.InitiatedBy).HasMaxLength(200).IsRequired();
        builder.Property(x => x.RolledBackBy).HasMaxLength(200);

        builder.HasIndex(x => new { x.CountryCode, x.FiscalYear, x.DatasetName });
        builder.HasIndex(x => x.FileHashSha256);
        builder.HasIndex(x => x.Status);
    }
}

public class IntegrationConnectorConfiguration : IEntityTypeConfiguration<IntegrationConnector>
{
    public void Configure(EntityTypeBuilder<IntegrationConnector> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CountryCode).HasMaxLength(8).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(128).IsRequired();
        builder.Property(x => x.BaseUrl).HasMaxLength(512);
        builder.Property(x => x.CronSchedule).HasMaxLength(64);
        builder.Property(x => x.PrecedenceOverride).HasMaxLength(64);

        builder.HasIndex(x => new { x.CountryCode, x.ConnectorType }).IsUnique();
        builder.HasOne(x => x.Country)
            .WithMany()
            .HasForeignKey(x => x.CountryCode)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class IntegrationSyncRunConfiguration : IEntityTypeConfiguration<IntegrationSyncRun>
{
    public void Configure(EntityTypeBuilder<IntegrationSyncRun> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.DatasetName).HasMaxLength(64).IsRequired();
        builder.Property(x => x.TriggeredBy).HasMaxLength(200).IsRequired();
        builder.Property(x => x.ErrorSummary).HasMaxLength(2000);

        builder.HasIndex(x => x.ConnectorId);
        builder.HasIndex(x => x.Status);
        builder.HasOne(x => x.Connector)
            .WithMany(c => c.SyncRuns)
            .HasForeignKey(x => x.ConnectorId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ApiClientConfiguration : IEntityTypeConfiguration<ApiClient>
{
    public void Configure(EntityTypeBuilder<ApiClient> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(128).IsRequired();
        builder.Property(x => x.KeyPrefix).HasMaxLength(24).IsRequired();
        builder.Property(x => x.KeyHash).HasMaxLength(256).IsRequired();
        builder.Property(x => x.HmacSecretEncrypted).HasMaxLength(512);
        builder.Property(x => x.AllowedCountryCodesCsv).HasMaxLength(256).IsRequired();
        builder.Property(x => x.AllowedDatasetsCsv).HasMaxLength(512).IsRequired();
        builder.Property(x => x.CreatedBy).HasMaxLength(200).IsRequired();

        builder.HasIndex(x => x.KeyPrefix).IsUnique();
    }
}

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CountryCode).HasMaxLength(8);
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Message).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.LinkUrl).HasMaxLength(512);

        builder.HasIndex(x => new { x.TargetUserId, x.IsRead });
        builder.HasIndex(x => new { x.CountryCode, x.TargetRole, x.IsRead });
    }
}

public class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.SequenceNumber).ValueGeneratedOnAdd();
        builder.Property(x => x.ActorName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.ActorRole).HasMaxLength(64);
        builder.Property(x => x.CountryCode).HasMaxLength(8);
        builder.Property(x => x.EntityType).HasMaxLength(128).IsRequired();
        builder.Property(x => x.EntityId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Action).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Details).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.IpAddress).HasMaxLength(64);
        builder.Property(x => x.UserAgent).HasMaxLength(512);
        builder.Property(x => x.CorrelationId).HasMaxLength(64);
        builder.Property(x => x.PrevHash).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Hash).HasMaxLength(64).IsRequired();

        builder.HasIndex(x => x.SequenceNumber).IsUnique();
        builder.HasIndex(x => new { x.TimestampUtc, x.ActorId });
        builder.HasIndex(x => new { x.CountryCode, x.TimestampUtc });
        builder.HasIndex(x => new { x.EntityType, x.EntityId });
    }
}
