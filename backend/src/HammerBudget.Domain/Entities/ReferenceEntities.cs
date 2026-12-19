using HammerBudget.Domain.Common;
using HammerBudget.Domain.Enums;

namespace HammerBudget.Domain.Entities;

public class Country
{
    public string CountryCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CurrencyCode { get; set; } = string.Empty;
    public int CurrencyDecimals { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<CountryTaxFxRate> TaxFxRates { get; set; } = new List<CountryTaxFxRate>();
}

public class CountryTaxFxRate : IngestionTrackedEntity
{
    public Guid Id { get; set; }
    public string CountryCode { get; set; } = string.Empty;
    public int FiscalYear { get; set; }
    public decimal FxRateToUsd { get; set; }
    public decimal VatRate { get; set; }
    public decimal WhtRate { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public Country? Country { get; set; }
}

public class QbAccount
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public QbAccountCategory Category { get; set; }
    public string ColorGroup { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public class OthersRateCardItem
{
    public Guid Id { get; set; }
    public string Category { get; set; } = string.Empty;
    public string ItemType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string QbAccountCode { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;

    public QbAccount? QbAccount { get; set; }
}

public class QbAccountMapping : IngestionTrackedEntity
{
    public Guid Id { get; set; }
    public string QbAccountCode { get; set; } = string.Empty;
    public string QbAccountName { get; set; } = string.Empty;
    public FinancialMetricCategory MetricCategory { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public QbAccount? QbAccount { get; set; }
}
