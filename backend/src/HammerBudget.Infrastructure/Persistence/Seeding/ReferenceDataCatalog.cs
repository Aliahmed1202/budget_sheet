using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;

namespace HammerBudget.Infrastructure.Persistence.Seeding;

public static class ReferenceDataCatalog
{
    public static readonly int[] DefaultFiscalYears = [2026, 2027];

    public record CountrySeedSpec(
        string CountryCode,
        string Name,
        string CurrencyCode,
        int CurrencyDecimals,
        decimal FxRateToUsd,
        decimal VatRate,
        decimal WhtRate);

    public static IReadOnlyList<CountrySeedSpec> Countries { get; } =
    [
        new("DZ", "Algeria", "DZD", 2, 135.0m, 0.19m, 0.03m),
        new("CI", "Ivory Coast", "XOF", 0, 605.0m, 0.18m, 0.03m),
        new("BJ", "Benin", "XOF", 0, 605.0m, 0.18m, 0.03m),
        new("BF", "Burkina Faso", "XOF", 0, 605.0m, 0.18m, 0.03m),
        new("CM", "Cameroon", "XAF", 0, 605.0m, 0.1925m, 0.03m),
        new("SN", "Senegal", "XOF", 0, 605.0m, 0.18m, 0.03m),
        new("TG", "Togo", "XOF", 0, 605.0m, 0.18m, 0.03m),
        new("GN", "Guinea", "GNF", 0, 8600.0m, 0.18m, 0.03m),
        new("TD", "Chad", "XAF", 0, 605.0m, 0.18m, 0.03m),
        new("UG", "Uganda", "UGX", 0, 3700.0m, 0.18m, 0.06m),
        new("NE", "Niger", "XOF", 0, 605.0m, 0.19m, 0.03m)
    ];

    public static IReadOnlyList<QbAccount> QbAccounts { get; } =
    [
        // Green — Resources (5)
        CreateQb("2010", "Courses and training expenses", QbAccountCategory.RESOURCES, "Green", 1),
        CreateQb("2030", "Salaries Expenses", QbAccountCategory.RESOURCES, "Green", 2),
        CreateQb("2031", "Salaries Tax expenses", QbAccountCategory.RESOURCES, "Green", 3),
        CreateQb("20321", "Company share expenses", QbAccountCategory.RESOURCES, "Green", 4),
        CreateQb("20322", "Employee share expenses", QbAccountCategory.RESOURCES, "Green", 5),

        // Orange — Subco (1)
        CreateQb("2034", "Subcontracting expenses", QbAccountCategory.SUBCO, "Orange", 6),

        // Gray — Material (1)
        CreateQb("2024", "Material expenses", QbAccountCategory.MATERIAL, "Gray", 7),

        // Yellow — Others (8)
        CreateQb("20011", "Hotels", QbAccountCategory.OTHERS, "Yellow", 8),
        CreateQb("20012", "Flat rent", QbAccountCategory.OTHERS, "Yellow", 9),
        CreateQb("2003", "Allowances", QbAccountCategory.OTHERS, "Yellow", 10),
        CreateQb("2006", "Car Rent Expenses", QbAccountCategory.OTHERS, "Yellow", 11),
        CreateQb("20081", "Mobile charge", QbAccountCategory.OTHERS, "Yellow", 12),
        CreateQb("2017", "Fuel Expenses", QbAccountCategory.OTHERS, "Yellow", 13),
        CreateQb("2025", "Medical Expenses", QbAccountCategory.OTHERS, "Yellow", 14),
        CreateQb("20371", "Site Delivery expenses", QbAccountCategory.OTHERS, "Yellow", 15),

        // Blue — Misc (36)
        CreateQb("2004", "Bank charges", QbAccountCategory.MISC, "Blue", 16),
        CreateQb("2005", "Bonus", QbAccountCategory.MISC, "Blue", 17),
        CreateQb("2007", "Commissions", QbAccountCategory.MISC, "Blue", 18),
        CreateQb("20082", "Fixed telephone", QbAccountCategory.MISC, "Blue", 19),
        CreateQb("20083", "Internet and server expenses", QbAccountCategory.MISC, "Blue", 20),
        CreateQb("20091", "Consultancy Local", QbAccountCategory.MISC, "Blue", 21),
        CreateQb("20092", "Consultancy Expat", QbAccountCategory.MISC, "Blue", 22),
        CreateQb("2011", "Customs clearance expenses", QbAccountCategory.MISC, "Blue", 23),
        CreateQb("2012", "Daily Labor Expense", QbAccountCategory.MISC, "Blue", 24),
        CreateQb("2013", "Declaration expenses", QbAccountCategory.MISC, "Blue", 25),
        CreateQb("2016", "Flight Ticket & Visa Expenses", QbAccountCategory.MISC, "Blue", 26),
        CreateQb("2018", "Hospitality Expenses", QbAccountCategory.MISC, "Blue", 27),
        CreateQb("20201", "Computer maintenance", QbAccountCategory.MISC, "Blue", 28),
        CreateQb("20202", "Software", QbAccountCategory.MISC, "Blue", 29),
        CreateQb("2021", "Kitchen supplies expenses", QbAccountCategory.MISC, "Blue", 30),
        CreateQb("2022", "Legalities Expenses", QbAccountCategory.MISC, "Blue", 31),
        CreateQb("20231", "Car maintenance & repair", QbAccountCategory.MISC, "Blue", 32),
        CreateQb("20232", "Equipment maintenance expenses", QbAccountCategory.MISC, "Blue", 33),
        CreateQb("20233", "Furniture maintenance & repair", QbAccountCategory.MISC, "Blue", 34),
        CreateQb("2026", "Overtime Expenses", QbAccountCategory.MISC, "Blue", 35),
        CreateQb("2027", "Parking Expenses", QbAccountCategory.MISC, "Blue", 36),
        CreateQb("2028", "Posting & Stamps Expenses", QbAccountCategory.MISC, "Blue", 37),
        CreateQb("20292", "Warehouse rent expenses", QbAccountCategory.MISC, "Blue", 38),
        CreateQb("20293", "Equipment rent expenses", QbAccountCategory.MISC, "Blue", 39),
        CreateQb("20323", "Colleague Box", QbAccountCategory.MISC, "Blue", 40),
        CreateQb("2033", "Stationary Expenses", QbAccountCategory.MISC, "Blue", 41),
        CreateQb("2036", "Tips expenses", QbAccountCategory.MISC, "Blue", 42),
        CreateQb("20372", "Taxi's", QbAccountCategory.MISC, "Blue", 43),
        CreateQb("20373", "Transit Traffic expenses", QbAccountCategory.MISC, "Blue", 44),
        CreateQb("20374", "Other transportation", QbAccountCategory.MISC, "Blue", 45),
        CreateQb("2038", "Electricity consumption& water", QbAccountCategory.MISC, "Blue", 46),
        CreateQb("2039", "Cleaning expenses", QbAccountCategory.MISC, "Blue", 47),
        CreateQb("2040", "Customer deduction", QbAccountCategory.MISC, "Blue", 48),
        CreateQb("2041", "Other Expenses", QbAccountCategory.MISC, "Blue", 49),
        CreateQb("2043", "CSI Expenses", QbAccountCategory.MISC, "Blue", 50),
        CreateQb("2044", "Penalties", QbAccountCategory.MISC, "Blue", 51)
    ];

    public static IReadOnlyList<OthersRateCardItem> OthersRateCardItems { get; } =
    [
        // Car Rent (3)
        CreateRate("Car Rent", "Type A", "Car lease", "2006", "Car/Month", 1),
        CreateRate("Car Rent", "Type B", "4X2 Car", "2006", "Car/Month", 2),
        CreateRate("Car Rent", "Type C", "4X4 Car", "2006", "Car/Month", 3),

        // Travel Allowance (3)
        CreateRate("Travel Allowance", "Type A", "Team Leader", "2003", "Amount/Day", 4),
        CreateRate("Travel Allowance", "Type B", "Technician", "2003", "Amount/Day", 5),
        CreateRate("Travel Allowance", "Type C", "Driver", "2003", "Amount/Day", 6),

        // Hotel (5)
        CreateRate("Hotel", "Type A", "Hotel Type A", "20011", "Amount/Night", 7),
        CreateRate("Hotel", "Type B", "Hotel Type B", "20011", "Amount/Night", 8),
        CreateRate("Hotel", "Type C", "Hotel Type C", "20011", "Amount/Night", 9),
        CreateRate("Hotel", "Type D", "Hotel Type D", "20011", "Amount/Night", 10),
        CreateRate("Hotel", "Type E", "Hotel Type E", "20011", "Amount/Night", 11),

        // Mobile (3)
        CreateRate("Mobile", "Type A", "TYPE 1", "20081", "Amount/Month", 12),
        CreateRate("Mobile", "Type B", "TYPE 2", "20081", "Amount/Month", 13),
        CreateRate("Mobile", "Type C", "TYPE 3", "20081", "Amount/Month", 14),

        // Fuel (3)
        CreateRate("Fuel", "Type A", "Teams Car", "2017", "Amount/Month", 15),
        CreateRate("Fuel", "Type B", "Truck", "2017", "Amount/Month", 16),
        CreateRate("Fuel", "Type C", "Car rent & machine", "2017", "Amount/Month", 17),

        // Site Delivery (4)
        CreateRate("Site Delivery", "Type A", "Inside Abidjan", "20371", "Amount/Site", 18),
        CreateRate("Site Delivery", "Type B", "Outside Abidjan TE", "20371", "Amount/Site", 19),
        CreateRate("Site Delivery", "Type C", "Tower transport", "20371", "Amount/Site", 20),
        CreateRate("Site Delivery", "Type D", "Telecom transport", "20371", "Amount/Site", 21),

        // Medical (3)
        CreateRate("Medical", "Type A", "TYPE 1", "2025", "Amount/Month", 22),
        CreateRate("Medical", "Type B", "TYPE 2", "2025", "Amount/Month", 23),
        CreateRate("Medical", "Type C", "TYPE 3", "2025", "Amount/Month", 24),

        // Flat Rent (5)
        CreateRate("Flat Rent", "Type A", "Flat Rent Type A", "20012", "Amount/Month", 25),
        CreateRate("Flat Rent", "Type B", "Flat Rent Type B", "20012", "Amount/Month", 26),
        CreateRate("Flat Rent", "Type C", "Flat Rent Type C", "20012", "Amount/Month", 27),
        CreateRate("Flat Rent", "Type D", "Flat Rent Type D", "20012", "Amount/Month", 28),
        CreateRate("Flat Rent", "Type E", "Flat Rent Type E", "20012", "Amount/Month", 29)
    ];

    public static FinancialMetricCategory MapQbCategoryToMetric(QbAccountCategory category) =>
        category switch
        {
            QbAccountCategory.RESOURCES => FinancialMetricCategory.COGS_RESOURCES,
            QbAccountCategory.SUBCO => FinancialMetricCategory.COGS_SUBCO,
            QbAccountCategory.MATERIAL => FinancialMetricCategory.COGS_MATERIALS,
            QbAccountCategory.OTHERS => FinancialMetricCategory.COGS_OTHER,
            QbAccountCategory.MISC => FinancialMetricCategory.COGS_MISC,
            QbAccountCategory.GA => FinancialMetricCategory.GA,
            _ => FinancialMetricCategory.OTHER_OPEX
        };

    private static QbAccount CreateQb(string code, string name, QbAccountCategory category, string colorGroup, int sortOrder) =>
        new()
        {
            Code = code,
            Name = name,
            DisplayName = $"{code} {name}",
            Category = category,
            ColorGroup = colorGroup,
            SortOrder = sortOrder,
            IsActive = true
        };

    private static OthersRateCardItem CreateRate(
        string category,
        string itemType,
        string description,
        string qbAccountCode,
        string unit,
        int sortOrder) =>
        new()
        {
            Id = Guid.NewGuid(),
            Category = category,
            ItemType = itemType,
            Description = description,
            QbAccountCode = qbAccountCode,
            Unit = unit,
            SortOrder = sortOrder,
            IsActive = true
        };
}
