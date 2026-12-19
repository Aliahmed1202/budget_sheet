using FluentAssertions;
using HammerBudget.Domain.Entities;
using HammerBudget.Infrastructure.Persistence;
using HammerBudget.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace HammerBudget.UnitTests;

public class SchemaAndSeederTests
{
    private static AppDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public void DbModel_ShouldConfigureRowVersions_FilteredManagerIndex_AndDecimalPrecision()
    {
        using var db = CreateInMemoryContext();
        IModel model = db.Model;

        Type[] versionedTypes =
        [
            typeof(User),
            typeof(AnnualForecast),
            typeof(MonthlyClose),
            typeof(ForecastChangeRequest)
        ];

        foreach (var type in versionedTypes)
        {
            var entityType = model.FindEntityType(type);
            entityType.Should().NotBeNull();
            var rowVersion = entityType!.FindProperty("RowVersion");
            rowVersion.Should().NotBeNull();
            rowVersion!.IsConcurrencyToken.Should().BeTrue();
        }

        var userEntity = model.FindEntityType(typeof(User))!;
        var managerIndex = userEntity.GetIndexes()
            .FirstOrDefault(i => i.GetDatabaseName() == "IX_Users_ActiveCountryManager_Unique");
        managerIndex.Should().NotBeNull();
        managerIndex!.IsUnique.Should().BeTrue();

        foreach (var entityType in model.GetEntityTypes())
        {
            foreach (var prop in entityType.GetProperties().Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
            {
                prop.GetPrecision().Should().Be(18, $"{entityType.ClrType.Name}.{prop.Name} must have precision 18");
                prop.GetScale().Should().BeOneOf(2, 6);
            }
        }
    }

    [Fact]
    public async Task ReferenceDataSeeder_ShouldBeIdempotent_AndWriteHashChainedAuditEvent()
    {
        using var db = CreateInMemoryContext();
        var seeder = new ReferenceDataSeeder(db);

        int firstInsertCount = await seeder.SeedAsync();
        // 11 countries + 22 TaxFx (11*2) + 51 QB + 29 rate card + 51 mappings = 164
        firstInsertCount.Should().Be(164);
        (await db.Countries.CountAsync()).Should().Be(11);
        (await db.CountryTaxFxRates.CountAsync()).Should().Be(22);
        (await db.QbAccounts.CountAsync()).Should().Be(51);
        (await db.OthersRateCardItems.CountAsync()).Should().Be(29);
        (await db.QbAccountMappings.CountAsync()).Should().Be(51);
        (await db.AuditEvents.CountAsync()).Should().Be(1);

        var audit = await db.AuditEvents.SingleAsync();
        audit.Action.Should().Be("REFERENCE_DATA_SEEDED");
        audit.PrevHash.Should().Be(new string('0', 64));
        audit.Hash.Should().HaveLength(64);

        int secondInsertCount = await seeder.SeedAsync();
        secondInsertCount.Should().Be(0);
        (await db.AuditEvents.CountAsync()).Should().Be(1);
    }
}
