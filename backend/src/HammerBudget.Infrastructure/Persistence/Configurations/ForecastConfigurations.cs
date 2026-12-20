using HammerBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HammerBudget.Infrastructure.Persistence.Configurations;

public class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(64).IsRequired();
        builder.Property(x => x.CountryCode).HasMaxLength(8).IsRequired();
        builder.Property(x => x.Customer).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(300).IsRequired();
        builder.Property(x => x.Sector).HasMaxLength(64).IsRequired();
        builder.Property(x => x.QbCostCenter).HasMaxLength(128).IsRequired();
        builder.Property(x => x.PaymentTermsValue).HasPrecision(18, 6);
        builder.Property(x => x.DeletedBy).HasMaxLength(200);
        builder.Property(x => x.SourceRef).HasMaxLength(256);
        builder.Property(x => x.ImportedBy).HasMaxLength(200);

        builder.HasIndex(x => x.CountryCode);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => new { x.CountryCode, x.Code })
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");

        builder.HasOne(x => x.Country)
            .WithMany()
            .HasForeignKey(x => x.CountryCode)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class AnnualForecastConfiguration : IEntityTypeConfiguration<AnnualForecast>
{
    public void Configure(EntityTypeBuilder<AnnualForecast> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CountryCode).HasMaxLength(8).IsRequired();
        builder.Property(x => x.FinanceDelegationRequestNote).HasMaxLength(1000);
        builder.Property(x => x.FinanceDelegationRequestedBy).HasMaxLength(200);
        builder.Property(x => x.ReviewComments).HasMaxLength(2000);
        builder.Property(x => x.SubmittedBy).HasMaxLength(200);
        builder.Property(x => x.ApprovedBy).HasMaxLength(200);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.Property(x => x.OtherRevenueSalesM01).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueSalesM02).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueSalesM03).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueSalesM04).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueSalesM05).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueSalesM06).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueSalesM07).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueSalesM08).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueSalesM09).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueSalesM10).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueSalesM11).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueSalesM12).HasPrecision(18, 6);

        builder.Property(x => x.OtherRevenueCogsM01).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueCogsM02).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueCogsM03).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueCogsM04).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueCogsM05).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueCogsM06).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueCogsM07).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueCogsM08).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueCogsM09).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueCogsM10).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueCogsM11).HasPrecision(18, 6);
        builder.Property(x => x.OtherRevenueCogsM12).HasPrecision(18, 6);

        builder.Property(x => x.OtherExpensesM01).HasPrecision(18, 6);
        builder.Property(x => x.OtherExpensesM02).HasPrecision(18, 6);
        builder.Property(x => x.OtherExpensesM03).HasPrecision(18, 6);
        builder.Property(x => x.OtherExpensesM04).HasPrecision(18, 6);
        builder.Property(x => x.OtherExpensesM05).HasPrecision(18, 6);
        builder.Property(x => x.OtherExpensesM06).HasPrecision(18, 6);
        builder.Property(x => x.OtherExpensesM07).HasPrecision(18, 6);
        builder.Property(x => x.OtherExpensesM08).HasPrecision(18, 6);
        builder.Property(x => x.OtherExpensesM09).HasPrecision(18, 6);
        builder.Property(x => x.OtherExpensesM10).HasPrecision(18, 6);
        builder.Property(x => x.OtherExpensesM11).HasPrecision(18, 6);
        builder.Property(x => x.OtherExpensesM12).HasPrecision(18, 6);

        builder.Property(x => x.DepreciationExpensesM01).HasPrecision(18, 6);
        builder.Property(x => x.DepreciationExpensesM02).HasPrecision(18, 6);
        builder.Property(x => x.DepreciationExpensesM03).HasPrecision(18, 6);
        builder.Property(x => x.DepreciationExpensesM04).HasPrecision(18, 6);
        builder.Property(x => x.DepreciationExpensesM05).HasPrecision(18, 6);
        builder.Property(x => x.DepreciationExpensesM06).HasPrecision(18, 6);
        builder.Property(x => x.DepreciationExpensesM07).HasPrecision(18, 6);
        builder.Property(x => x.DepreciationExpensesM08).HasPrecision(18, 6);
        builder.Property(x => x.DepreciationExpensesM09).HasPrecision(18, 6);
        builder.Property(x => x.DepreciationExpensesM10).HasPrecision(18, 6);
        builder.Property(x => x.DepreciationExpensesM11).HasPrecision(18, 6);
        builder.Property(x => x.DepreciationExpensesM12).HasPrecision(18, 6);

        builder.Property(x => x.ExchangeGainLossM01).HasPrecision(18, 6);
        builder.Property(x => x.ExchangeGainLossM02).HasPrecision(18, 6);
        builder.Property(x => x.ExchangeGainLossM03).HasPrecision(18, 6);
        builder.Property(x => x.ExchangeGainLossM04).HasPrecision(18, 6);
        builder.Property(x => x.ExchangeGainLossM05).HasPrecision(18, 6);
        builder.Property(x => x.ExchangeGainLossM06).HasPrecision(18, 6);
        builder.Property(x => x.ExchangeGainLossM07).HasPrecision(18, 6);
        builder.Property(x => x.ExchangeGainLossM08).HasPrecision(18, 6);
        builder.Property(x => x.ExchangeGainLossM09).HasPrecision(18, 6);
        builder.Property(x => x.ExchangeGainLossM10).HasPrecision(18, 6);
        builder.Property(x => x.ExchangeGainLossM11).HasPrecision(18, 6);
        builder.Property(x => x.ExchangeGainLossM12).HasPrecision(18, 6);

        builder.Property(x => x.InterestExpenseM01).HasPrecision(18, 6);
        builder.Property(x => x.InterestExpenseM02).HasPrecision(18, 6);
        builder.Property(x => x.InterestExpenseM03).HasPrecision(18, 6);
        builder.Property(x => x.InterestExpenseM04).HasPrecision(18, 6);
        builder.Property(x => x.InterestExpenseM05).HasPrecision(18, 6);
        builder.Property(x => x.InterestExpenseM06).HasPrecision(18, 6);
        builder.Property(x => x.InterestExpenseM07).HasPrecision(18, 6);
        builder.Property(x => x.InterestExpenseM08).HasPrecision(18, 6);
        builder.Property(x => x.InterestExpenseM09).HasPrecision(18, 6);
        builder.Property(x => x.InterestExpenseM10).HasPrecision(18, 6);
        builder.Property(x => x.InterestExpenseM11).HasPrecision(18, 6);
        builder.Property(x => x.InterestExpenseM12).HasPrecision(18, 6);

        builder.HasIndex(x => new { x.CountryCode, x.FiscalYear }).IsUnique();
        builder.HasIndex(x => x.Status);

        builder.HasOne(x => x.Country)
            .WithMany()
            .HasForeignKey(x => x.CountryCode)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ForecastVersionSnapshotConfiguration : IEntityTypeConfiguration<ForecastVersionSnapshot>
{
    public void Configure(EntityTypeBuilder<ForecastVersionSnapshot> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CreatedBy).HasMaxLength(200).IsRequired();
        builder.HasIndex(x => new { x.ForecastId, x.Version });
        builder.HasOne(x => x.Forecast)
            .WithMany(f => f.VersionSnapshots)
            .HasForeignKey(x => x.ForecastId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ForecastProjectLineConfiguration : IEntityTypeConfiguration<ForecastProjectLine>
{
    public void Configure(EntityTypeBuilder<ForecastProjectLine> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.AvgPriceLocal).HasPrecision(18, 6);
        builder.Property(x => x.PaymentTermsValue).HasPrecision(18, 6);
        builder.Property(x => x.AvgQtyM01).HasPrecision(18, 6);
        builder.Property(x => x.AvgQtyM02).HasPrecision(18, 6);
        builder.Property(x => x.AvgQtyM03).HasPrecision(18, 6);
        builder.Property(x => x.AvgQtyM04).HasPrecision(18, 6);
        builder.Property(x => x.AvgQtyM05).HasPrecision(18, 6);
        builder.Property(x => x.AvgQtyM06).HasPrecision(18, 6);
        builder.Property(x => x.AvgQtyM07).HasPrecision(18, 6);
        builder.Property(x => x.AvgQtyM08).HasPrecision(18, 6);
        builder.Property(x => x.AvgQtyM09).HasPrecision(18, 6);
        builder.Property(x => x.AvgQtyM10).HasPrecision(18, 6);
        builder.Property(x => x.AvgQtyM11).HasPrecision(18, 6);
        builder.Property(x => x.AvgQtyM12).HasPrecision(18, 6);
        builder.Property(x => x.OpenAssumptions).HasMaxLength(2000);
        builder.Property(x => x.SourceRef).HasMaxLength(256);
        builder.Property(x => x.ImportedBy).HasMaxLength(200);

        builder.HasIndex(x => new { x.ForecastId, x.ProjectId }).IsUnique();
        builder.HasIndex(x => x.ProjectId);

        builder.HasOne(x => x.Forecast)
            .WithMany(f => f.ProjectLines)
            .HasForeignKey(x => x.ForecastId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Project)
            .WithMany()
            .HasForeignKey(x => x.ProjectId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ForecastSiteTypeConfiguration : IEntityTypeConfiguration<ForecastSiteType>
{
    public void Configure(EntityTypeBuilder<ForecastSiteType> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TypeCode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(240).IsRequired();
        builder.Property(x => x.UnitPriceLocal).HasPrecision(18, 6);
        builder.Property(x => x.M01).HasPrecision(18, 6);
        builder.Property(x => x.M02).HasPrecision(18, 6);
        builder.Property(x => x.M03).HasPrecision(18, 6);
        builder.Property(x => x.M04).HasPrecision(18, 6);
        builder.Property(x => x.M05).HasPrecision(18, 6);
        builder.Property(x => x.M06).HasPrecision(18, 6);
        builder.Property(x => x.M07).HasPrecision(18, 6);
        builder.Property(x => x.M08).HasPrecision(18, 6);
        builder.Property(x => x.M09).HasPrecision(18, 6);
        builder.Property(x => x.M10).HasPrecision(18, 6);
        builder.Property(x => x.M11).HasPrecision(18, 6);
        builder.Property(x => x.M12).HasPrecision(18, 6);
        builder.Property(x => x.SourceRef).HasMaxLength(256);
        builder.Property(x => x.ImportedBy).HasMaxLength(200);

        builder.HasIndex(x => new { x.ForecastProjectLineId, x.TypeCode }).IsUnique();
        builder.HasOne(x => x.ForecastProjectLine)
            .WithMany(l => l.SiteTypes)
            .HasForeignKey(x => x.ForecastProjectLineId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ForecastResourceLineConfiguration : IEntityTypeConfiguration<ForecastResourceLine>
{
    public void Configure(EntityTypeBuilder<ForecastResourceLine> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EmployeeId).HasMaxLength(64).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Position).HasMaxLength(200).IsRequired();
        builder.Property(x => x.DeletedBy).HasMaxLength(200);
        builder.Property(x => x.SourceRef).HasMaxLength(256);
        builder.Property(x => x.ImportedBy).HasMaxLength(200);

        builder.HasIndex(x => x.ForecastId);
        builder.HasIndex(x => x.ProjectId);
        builder.HasIndex(x => x.AllocationType);

        builder.HasOne(x => x.Forecast)
            .WithMany(f => f.ResourceLines)
            .HasForeignKey(x => x.ForecastId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Project)
            .WithMany()
            .HasForeignKey(x => x.ProjectId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ForecastSubcoLineConfiguration : IEntityTypeConfiguration<ForecastSubcoLine>
{
    public void Configure(EntityTypeBuilder<ForecastSubcoLine> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.SiteTypeCode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(240).IsRequired();
        builder.Property(x => x.SubcoPct).HasPrecision(18, 6);
        builder.Property(x => x.AvgCostLocal).HasPrecision(18, 6);
        builder.Property(x => x.SourceRef).HasMaxLength(256);
        builder.Property(x => x.ImportedBy).HasMaxLength(200);

        builder.HasIndex(x => x.ForecastProjectLineId);
        builder.HasOne(x => x.ForecastProjectLine)
            .WithMany(l => l.SubcoLines)
            .HasForeignKey(x => x.ForecastProjectLineId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ForecastMaterialLineConfiguration : IEntityTypeConfiguration<ForecastMaterialLine>
{
    public void Configure(EntityTypeBuilder<ForecastMaterialLine> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.SiteTypeCode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.ItemDescription).HasMaxLength(240).IsRequired();
        builder.Property(x => x.UnitsPerSite).HasPrecision(18, 6);
        builder.Property(x => x.UnitCostLocal).HasPrecision(18, 6);
        builder.Property(x => x.SourceRef).HasMaxLength(256);
        builder.Property(x => x.ImportedBy).HasMaxLength(200);

        builder.HasIndex(x => x.ForecastProjectLineId);
        builder.HasOne(x => x.ForecastProjectLine)
            .WithMany(l => l.MaterialLines)
            .HasForeignKey(x => x.ForecastProjectLineId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ForecastCogsOtherDetailConfiguration : IEntityTypeConfiguration<ForecastCogsOtherDetail>
{
    public void Configure(EntityTypeBuilder<ForecastCogsOtherDetail> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Category).HasMaxLength(64).IsRequired();
        builder.Property(x => x.ItemType).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(240).IsRequired();
        builder.Property(x => x.QbAccountCode).HasMaxLength(16).IsRequired();
        builder.Property(x => x.Unit).HasMaxLength(64).IsRequired();
        builder.Property(x => x.UnitRateLocal).HasPrecision(18, 6);
        builder.Property(x => x.M01).HasPrecision(18, 6);
        builder.Property(x => x.M02).HasPrecision(18, 6);
        builder.Property(x => x.M03).HasPrecision(18, 6);
        builder.Property(x => x.M04).HasPrecision(18, 6);
        builder.Property(x => x.M05).HasPrecision(18, 6);
        builder.Property(x => x.M06).HasPrecision(18, 6);
        builder.Property(x => x.M07).HasPrecision(18, 6);
        builder.Property(x => x.M08).HasPrecision(18, 6);
        builder.Property(x => x.M09).HasPrecision(18, 6);
        builder.Property(x => x.M10).HasPrecision(18, 6);
        builder.Property(x => x.M11).HasPrecision(18, 6);
        builder.Property(x => x.M12).HasPrecision(18, 6);
        builder.Property(x => x.SourceRef).HasMaxLength(256);
        builder.Property(x => x.ImportedBy).HasMaxLength(200);

        builder.HasIndex(x => x.ForecastProjectLineId);
        builder.HasOne(x => x.ForecastProjectLine)
            .WithMany(l => l.CogsOtherDetails)
            .HasForeignKey(x => x.ForecastProjectLineId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ForecastMiscLineConfiguration : IEntityTypeConfiguration<ForecastMiscLine>
{
    public void Configure(EntityTypeBuilder<ForecastMiscLine> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Description).HasMaxLength(240).IsRequired();
        builder.Property(x => x.QbAccountCode).HasMaxLength(16).IsRequired();
        builder.Property(x => x.SourceRef).HasMaxLength(256);
        builder.Property(x => x.ImportedBy).HasMaxLength(200);

        builder.HasIndex(x => x.ForecastProjectLineId);
        builder.HasOne(x => x.ForecastProjectLine)
            .WithMany(l => l.MiscLines)
            .HasForeignKey(x => x.ForecastProjectLineId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ForecastMilestoneConfiguration : IEntityTypeConfiguration<ForecastMilestone>
{
    public void Configure(EntityTypeBuilder<ForecastMilestone> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.BillingPct).HasPrecision(18, 6);
        builder.Property(x => x.DurationValue).HasPrecision(18, 6);
        builder.Property(x => x.SourceRef).HasMaxLength(256);
        builder.Property(x => x.ImportedBy).HasMaxLength(200);

        builder.HasIndex(x => new { x.ForecastProjectLineId, x.SlotOrder }).IsUnique();
        builder.HasOne(x => x.ForecastProjectLine)
            .WithMany(l => l.Milestones)
            .HasForeignKey(x => x.ForecastProjectLineId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ForecastGaLineConfiguration : IEntityTypeConfiguration<ForecastGaLine>
{
    public void Configure(EntityTypeBuilder<ForecastGaLine> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Department).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(128).IsRequired();
        builder.Property(x => x.QbAccountCode).HasMaxLength(16).IsRequired();
        builder.Property(x => x.DeletedBy).HasMaxLength(200);
        builder.Property(x => x.SourceRef).HasMaxLength(256);
        builder.Property(x => x.ImportedBy).HasMaxLength(200);

        builder.HasIndex(x => x.ForecastId);
        builder.HasOne(x => x.Forecast)
            .WithMany(f => f.GaLines)
            .HasForeignKey(x => x.ForecastId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ForecastCashFlowInputConfiguration : IEntityTypeConfiguration<ForecastCashFlowInput>
{
    public void Configure(EntityTypeBuilder<ForecastCashFlowInput> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.SourceRef).HasMaxLength(256);
        builder.Property(x => x.ImportedBy).HasMaxLength(200);

        builder.HasIndex(x => x.ForecastId).IsUnique();
        builder.HasOne(x => x.Forecast)
            .WithOne(f => f.CashFlowInput)
            .HasForeignKey<ForecastCashFlowInput>(x => x.ForecastId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ForecastOpeningLiabilityLineConfiguration : IEntityTypeConfiguration<ForecastOpeningLiabilityLine>
{
    public void Configure(EntityTypeBuilder<ForecastOpeningLiabilityLine> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.LiabilityType).HasMaxLength(16).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(160).IsRequired();
        builder.Property(x => x.CounterpartyOrAccount).HasMaxLength(160).IsRequired();
        builder.Property(x => x.QbAccountCode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.OpeningBalanceLocal).HasPrecision(18, 2);
        builder.Property(x => x.M01).HasPrecision(18, 2);
        builder.Property(x => x.M02).HasPrecision(18, 2);
        builder.Property(x => x.M03).HasPrecision(18, 2);
        builder.Property(x => x.M04).HasPrecision(18, 2);
        builder.Property(x => x.M05).HasPrecision(18, 2);
        builder.Property(x => x.M06).HasPrecision(18, 2);
        builder.Property(x => x.M07).HasPrecision(18, 2);
        builder.Property(x => x.M08).HasPrecision(18, 2);
        builder.Property(x => x.M09).HasPrecision(18, 2);
        builder.Property(x => x.M10).HasPrecision(18, 2);
        builder.Property(x => x.M11).HasPrecision(18, 2);
        builder.Property(x => x.M12).HasPrecision(18, 2);

        builder.HasIndex(x => x.ForecastId);
        builder.HasOne(x => x.Forecast)
            .WithMany(f => f.OpeningLiabilityLines)
            .HasForeignKey(x => x.ForecastId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
