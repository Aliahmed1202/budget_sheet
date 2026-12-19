using FluentAssertions;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence.Seeding;

namespace HammerBudget.UnitTests;

public class ReferenceDataCatalogTests
{
    [Fact]
    public void Countries_ShouldMatchAllElevenSpecCountries()
    {
        ReferenceDataCatalog.Countries.Should().HaveCount(11);
        ReferenceDataCatalog.Countries.Select(c => c.CountryCode)
            .Should().BeEquivalentTo(["DZ", "CI", "BJ", "BF", "CM", "SN", "TG", "GN", "TD", "UG", "NE"]);

        var benin = ReferenceDataCatalog.Countries.Single(c => c.CountryCode == "BJ");
        benin.CurrencyCode.Should().Be("XOF");
        benin.CurrencyDecimals.Should().Be(0);
        benin.FxRateToUsd.Should().Be(605.0m);
        benin.VatRate.Should().Be(0.18m);
        benin.WhtRate.Should().Be(0.03m);
    }

    [Fact]
    public void QbAccounts_ShouldHaveExactFiftyOneAccountsByCategory()
    {
        ReferenceDataCatalog.QbAccounts.Should().HaveCount(51);
        ReferenceDataCatalog.QbAccounts.Select(a => a.Code).Should().OnlyHaveUniqueItems();

        ReferenceDataCatalog.QbAccounts.Count(a => a.Category == QbAccountCategory.RESOURCES && a.ColorGroup == "Green").Should().Be(5);
        ReferenceDataCatalog.QbAccounts.Count(a => a.Category == QbAccountCategory.SUBCO && a.ColorGroup == "Orange").Should().Be(1);
        ReferenceDataCatalog.QbAccounts.Count(a => a.Category == QbAccountCategory.MATERIAL && a.ColorGroup == "Gray").Should().Be(1);
        ReferenceDataCatalog.QbAccounts.Count(a => a.Category == QbAccountCategory.OTHERS && a.ColorGroup == "Yellow").Should().Be(8);
        ReferenceDataCatalog.QbAccounts.Count(a => a.Category == QbAccountCategory.MISC && a.ColorGroup == "Blue").Should().Be(36);
    }

    [Fact]
    public void OthersRateCardItems_ShouldHaveTwentyNineItemsLinkedToYellowQbAccounts()
    {
        ReferenceDataCatalog.OthersRateCardItems.Should().HaveCount(29);

        var yellowCodes = ReferenceDataCatalog.QbAccounts
            .Where(a => a.Category == QbAccountCategory.OTHERS)
            .Select(a => a.Code)
            .ToHashSet();

        foreach (var item in ReferenceDataCatalog.OthersRateCardItems)
        {
            yellowCodes.Should().Contain(item.QbAccountCode, $"item {item.Category}/{item.ItemType} must link to a Yellow Others QB account");
        }
    }
}
