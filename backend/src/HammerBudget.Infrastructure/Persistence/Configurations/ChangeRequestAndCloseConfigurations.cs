using HammerBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HammerBudget.Infrastructure.Persistence.Configurations;

public class ForecastChangeRequestConfiguration : IEntityTypeConfiguration<ForecastChangeRequest>
{
    public void Configure(EntityTypeBuilder<ForecastChangeRequest> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Reason).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.SubmittedBy).HasMaxLength(200).IsRequired();
        builder.Property(x => x.ReviewedBy).HasMaxLength(200);
        builder.Property(x => x.ReviewComments).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => x.ForecastId);
        builder.HasIndex(x => x.Status);
        builder.HasOne(x => x.Forecast)
            .WithMany(f => f.ChangeRequests)
            .HasForeignKey(x => x.ForecastId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ProposedLineChangeConfiguration : IEntityTypeConfiguration<ProposedLineChange>
{
    public void Configure(EntityTypeBuilder<ProposedLineChange> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EntityScope).HasMaxLength(64).IsRequired();
        builder.Property(x => x.MetricKey).HasMaxLength(128).IsRequired();
        builder.Property(x => x.OldValue).HasPrecision(18, 6);
        builder.Property(x => x.NewValue).HasPrecision(18, 6);
        builder.Property(x => x.DeltaValue).HasPrecision(18, 6);

        builder.HasIndex(x => x.ChangeRequestId);
        builder.HasIndex(x => x.ProjectId);
        builder.HasOne(x => x.ChangeRequest)
            .WithMany(cr => cr.ProposedChanges)
            .HasForeignKey(x => x.ChangeRequestId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ProjectTaxOverrideRequestConfiguration : IEntityTypeConfiguration<ProjectTaxOverrideRequest>
{
    public void Configure(EntityTypeBuilder<ProjectTaxOverrideRequest> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CountryCode).HasMaxLength(8).IsRequired();
        builder.Property(x => x.RequestedVatRate).HasPrecision(18, 6);
        builder.Property(x => x.RequestedWhtRate).HasPrecision(18, 6);
        builder.Property(x => x.Reason).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.SubmittedBy).HasMaxLength(200).IsRequired();
        builder.Property(x => x.ReviewedBy).HasMaxLength(200);
        builder.Property(x => x.ReviewComments).HasMaxLength(2000);

        builder.HasIndex(x => new { x.CountryCode, x.Status });
        builder.HasIndex(x => x.ProjectId);
        builder.HasOne(x => x.Project)
            .WithMany()
            .HasForeignKey(x => x.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class MonthlyCloseConfiguration : IEntityTypeConfiguration<Domain.Entities.MonthlyClose>
{
    public void Configure(EntityTypeBuilder<Domain.Entities.MonthlyClose> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CountryCode).HasMaxLength(8).IsRequired();
        builder.Property(x => x.SubmittedBy).HasMaxLength(200);
        builder.Property(x => x.ReviewedBy).HasMaxLength(200);
        builder.Property(x => x.ReviewComments).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => new { x.CountryCode, x.FiscalYear, x.MonthIndex }).IsUnique();
        builder.HasIndex(x => x.Status);

        builder.HasOne(x => x.Country)
            .WithMany()
            .HasForeignKey(x => x.CountryCode)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ActualsRecordConfiguration : IEntityTypeConfiguration<ActualsRecord>
{
    public void Configure(EntityTypeBuilder<ActualsRecord> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.QbAccountCode).HasMaxLength(16).IsRequired();
        builder.Property(x => x.ExternalReference).HasMaxLength(256);
        builder.Property(x => x.SourceRef).HasMaxLength(256);
        builder.Property(x => x.ImportedBy).HasMaxLength(200);

        builder.HasIndex(x => x.MonthlyCloseId);
        builder.HasIndex(x => x.ProjectId);
        builder.HasOne(x => x.MonthlyClose)
            .WithMany(m => m.ActualsRecords)
            .HasForeignKey(x => x.MonthlyCloseId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Project)
            .WithMany()
            .HasForeignKey(x => x.ProjectId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ReconciliationExceptionConfiguration : IEntityTypeConfiguration<ReconciliationException>
{
    public void Configure(EntityTypeBuilder<ReconciliationException> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CountryCode).HasMaxLength(8).IsRequired();
        builder.Property(x => x.ProjectCode).HasMaxLength(64);
        builder.Property(x => x.QbAccountCode).HasMaxLength(16);
        builder.Property(x => x.Description).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.ResolutionNote).HasMaxLength(1000);
        builder.Property(x => x.ResolvedBy).HasMaxLength(200);

        builder.HasIndex(x => x.MonthlyCloseId);
        builder.HasIndex(x => x.IngestionBatchId);
        builder.HasIndex(x => new { x.CountryCode, x.Status });

        builder.HasOne(x => x.MonthlyClose)
            .WithMany(m => m.ReconciliationExceptions)
            .HasForeignKey(x => x.MonthlyCloseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class PostCloseAdjustmentConfiguration : IEntityTypeConfiguration<PostCloseAdjustment>
{
    public void Configure(EntityTypeBuilder<PostCloseAdjustment> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.QbAccountCode).HasMaxLength(16).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.SubmittedBy).HasMaxLength(200).IsRequired();
        builder.Property(x => x.ReviewedBy).HasMaxLength(200);
        builder.Property(x => x.ReviewComments).HasMaxLength(2000);
        builder.Property(x => x.SourceRef).HasMaxLength(256);
        builder.Property(x => x.ImportedBy).HasMaxLength(200);

        builder.HasIndex(x => x.MonthlyCloseId);
        builder.HasIndex(x => x.Status);
        builder.HasOne(x => x.MonthlyClose)
            .WithMany(m => m.PostCloseAdjustments)
            .HasForeignKey(x => x.MonthlyCloseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
