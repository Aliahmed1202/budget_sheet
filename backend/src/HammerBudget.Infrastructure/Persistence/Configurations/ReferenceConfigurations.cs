using HammerBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HammerBudget.Infrastructure.Persistence.Configurations;

public class CountryConfiguration : IEntityTypeConfiguration<Country>
{
    public void Configure(EntityTypeBuilder<Country> builder)
    {
        builder.HasKey(x => x.CountryCode);
        builder.Property(x => x.CountryCode).HasMaxLength(8);
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.CurrencyCode).HasMaxLength(8).IsRequired();
    }
}

public class CountryTaxFxRateConfiguration : IEntityTypeConfiguration<CountryTaxFxRate>
{
    public void Configure(EntityTypeBuilder<CountryTaxFxRate> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CountryCode).HasMaxLength(8).IsRequired();
        builder.Property(x => x.FxRateToUsd).HasPrecision(18, 6);
        builder.Property(x => x.VatRate).HasPrecision(18, 6);
        builder.Property(x => x.WhtRate).HasPrecision(18, 6);
        builder.Property(x => x.SourceRef).HasMaxLength(256);
        builder.Property(x => x.ImportedBy).HasMaxLength(200);

        builder.HasIndex(x => new { x.CountryCode, x.FiscalYear }).IsUnique();
        builder.HasOne(x => x.Country)
            .WithMany(c => c.TaxFxRates)
            .HasForeignKey(x => x.CountryCode)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class QbAccountConfiguration : IEntityTypeConfiguration<QbAccount>
{
    public void Configure(EntityTypeBuilder<QbAccount> builder)
    {
        builder.HasKey(x => x.Code);
        builder.Property(x => x.Code).HasMaxLength(16);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.DisplayName).HasMaxLength(240).IsRequired();
        builder.Property(x => x.ColorGroup).HasMaxLength(32).IsRequired();
    }
}

public class OthersRateCardItemConfiguration : IEntityTypeConfiguration<OthersRateCardItem>
{
    public void Configure(EntityTypeBuilder<OthersRateCardItem> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Category).HasMaxLength(64).IsRequired();
        builder.Property(x => x.ItemType).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(200).IsRequired();
        builder.Property(x => x.QbAccountCode).HasMaxLength(16).IsRequired();
        builder.Property(x => x.Unit).HasMaxLength(64).IsRequired();

        builder.HasIndex(x => new { x.Category, x.ItemType }).IsUnique();
        builder.HasIndex(x => x.QbAccountCode);
        builder.HasOne(x => x.QbAccount)
            .WithMany()
            .HasForeignKey(x => x.QbAccountCode)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class QbAccountMappingConfiguration : IEntityTypeConfiguration<QbAccountMapping>
{
    public void Configure(EntityTypeBuilder<QbAccountMapping> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.QbAccountCode).HasMaxLength(16).IsRequired();
        builder.Property(x => x.QbAccountName).HasMaxLength(240).IsRequired();
        builder.Property(x => x.SourceRef).HasMaxLength(256);
        builder.Property(x => x.ImportedBy).HasMaxLength(200);

        builder.HasIndex(x => x.QbAccountCode).IsUnique();
        builder.HasOne(x => x.QbAccount)
            .WithMany()
            .HasForeignKey(x => x.QbAccountCode)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
