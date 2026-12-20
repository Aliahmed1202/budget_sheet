using System.Text.Json;
using FluentAssertions;
using HammerBudget.Application.Finance;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using HammerBudget.Infrastructure.Persistence.Seeding;
using HammerBudget.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.UnitTests.Finance;

public class FinanceEngineGoldenTests
{
    private sealed record GoldenFixture(
        decimal TotalSalesLocal,
        decimal TotalActivities,
        decimal TotalCogsResourcesLocal,
        decimal TotalCogsSubcoLocal,
        decimal TotalCogsMaterialsLocal,
        decimal TotalCogsOtherLocal,
        decimal TotalCogsLocal,
        decimal TotalMiscLocal,
        decimal TotalGrossProfitLocal,
        decimal TotalGaLocal,
        decimal TotalNetProfitLocal,
        decimal TotalSalesUsd,
        decimal TotalNetProfitUsd,
        decimal TotalInvoicingBeforeVatLocal,
        decimal TotalWhtPayableLocal,
        decimal TotalOperatingInflowLocal,
        decimal ClosingCashDecLocal);

    private static string FindRepoRoot()
    {
        string dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "docs", "golden-fixtures", "benin2026-golden.json")))
        {
            dir = Directory.GetParent(dir)?.FullName
                ?? throw new DirectoryNotFoundException("Could not locate repo root.");
        }
        return dir;
    }

    [Fact]
    public async Task ServerFinanceEngine_ShouldMatchBenin2026GoldenFixture_ToTheFranc()
    {
        string root = FindRepoRoot();
        string goldenJson = await File.ReadAllTextAsync(Path.Combine(root, "docs", "golden-fixtures", "benin2026-golden.json"));
        var golden = JsonSerializer.Deserialize<GoldenFixture>(goldenJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var db = new AppDbContext(options);

        await new ReferenceDataSeeder(db).SeedAsync();
        await new Benin2026DataSeeder(db, new AuditService(db)).SeedAsync();

        var forecast = await db.AnnualForecasts
            .Include(f => f.ProjectLines).ThenInclude(l => l.SiteTypes)
            .Include(f => f.ProjectLines).ThenInclude(l => l.SubcoLines)
            .Include(f => f.ProjectLines).ThenInclude(l => l.MaterialLines)
            .Include(f => f.ProjectLines).ThenInclude(l => l.CogsOtherDetails)
            .Include(f => f.ProjectLines).ThenInclude(l => l.MiscLines)
            .Include(f => f.ProjectLines).ThenInclude(l => l.Milestones)
            .Include(f => f.ResourceLines)
            .Include(f => f.GaLines)
            .Include(f => f.CashFlowInput)
            .FirstAsync(f => f.CountryCode == "BJ" && f.FiscalYear == 2026);

        var engine = new FinanceEngine();
        var pnl = engine.ComputeForecastPnl(forecast, 1m);

        pnl.TotalSales.Should().BeApproximately(golden.TotalSalesLocal, 1.0m);
        pnl.TotalActivities.Should().BeApproximately(golden.TotalActivities, 0.01m);
        pnl.TotalCogsResources.Should().Be(golden.TotalCogsResourcesLocal);
        pnl.TotalCogsSubco.Should().Be(golden.TotalCogsSubcoLocal);
        pnl.TotalCogsMaterials.Should().Be(golden.TotalCogsMaterialsLocal);
        pnl.TotalCogsOther.Should().Be(golden.TotalCogsOtherLocal);
        pnl.TotalCogs.Should().Be(golden.TotalCogsLocal);
        pnl.TotalMisc.Should().Be(golden.TotalMiscLocal);
        pnl.TotalGrossProfit.Should().BeApproximately(golden.TotalGrossProfitLocal, 1.0m);
        pnl.TotalGa.Should().Be(golden.TotalGaLocal);
        pnl.TotalNetProfit.Should().BeApproximately(golden.TotalNetProfitLocal, 1.0m);

        // BR-20: USD consolidation preserves exact margins
        var pnlUsd = engine.ComputeForecastPnl(forecast, 605m);
        pnlUsd.TotalSales.Should().BeApproximately(golden.TotalSalesUsd, 0.05m);
        pnlUsd.TotalNetProfit.Should().BeApproximately(golden.TotalNetProfitUsd, 0.05m);
        pnlUsd.GrossMarginPct!.Value.Should().BeApproximately(pnl.GrossMarginPct!.Value, 0.0001m);
        pnlUsd.NetProfitMarginPct!.Value.Should().BeApproximately(pnl.NetProfitMarginPct!.Value, 0.0001m);

        // Billing & Cash Flow parity (§5.5 & §5.6)
        var taxFx = await db.CountryTaxFxRates.FirstAsync(t => t.CountryCode == "BJ" && t.FiscalYear == 2026);
        var projects = await db.Projects.Where(p => p.CountryCode == "BJ").ToListAsync();
        var cf = engine.ComputeCountryCashFlow(forecast, taxFx, projects, 1m);

        cf.Sum(r => r.InvoicingBeforeVat).Should().BeApproximately(golden.TotalInvoicingBeforeVatLocal, 1.0m);
        cf.Sum(r => r.WhtPayable).Should().BeApproximately(golden.TotalWhtPayableLocal, 1.0m);
        cf.Sum(r => r.OperatingInflow).Should().BeApproximately(golden.TotalOperatingInflowLocal, 1.0m);
        cf[11].ClosingCash.Should().BeApproximately(golden.ClosingCashDecLocal, 1.0m);
    }

    [Fact]
    public void FinanceEngine_PropertyTests_ShouldEnforce_BR08_BR09_BR10_BR16_BR18()
    {
        var engine = new FinanceEngine();
        Guid projId = Guid.NewGuid();
        var forecast = new AnnualForecast
        {
            Id = Guid.NewGuid(),
            CountryCode = "BJ",
            FiscalYear = 2026,
            ResourceLines =
            [
                new ForecastResourceLine
                {
                    Id = Guid.NewGuid(), AllocationType = ResourceAllocationType.UNASSIGNED,
                    EmployeeId = "E1", FullName = "Unassigned", StartMonth = 0, EndMonth = 11, NetSalaryLocal = 500_000m
                },
                new ForecastResourceLine
                {
                    Id = Guid.NewGuid(), AllocationType = ResourceAllocationType.GA,
                    EmployeeId = "E2", FullName = "GA Staff", StartMonth = 0, EndMonth = 11, NetSalaryLocal = 100_000m
                },
                new ForecastResourceLine
                {
                    Id = Guid.NewGuid(), AllocationType = ResourceAllocationType.PROJECT, ProjectId = projId,
                    EmployeeId = "E3", FullName = "Proj Staff", StartMonth = 0, EndMonth = 11, NetSalaryLocal = 200_000m
                }
            ],
            GaLines =
            [
                new ForecastGaLine { Id = Guid.NewGuid(), Department = "Exec", Category = "Rent", QbAccountCode = "20291", M01 = 50_000m }
            ],
            ProjectLines =
            [
                new ForecastProjectLine
                {
                    Id = Guid.NewGuid(), ProjectId = projId, SalesInputMode = SalesInputMode.AVG_PRICE,
                    AvgPriceLocal = 1_000_000m, AvgQtyM01 = 5m,
                    MiscLines =
                    [
                        new ForecastMiscLine { Id = Guid.NewGuid(), Description = "Bank", QbAccountCode = "2004", M01 = 10_000m },
                        new ForecastMiscLine { Id = Guid.NewGuid(), Description = "InvalidFallback", QbAccountCode = "9999", M01 = 5_000m }
                    ],
                    Milestones =
                    [
                        new ForecastMilestone { Id = Guid.NewGuid(), SlotOrder = 1, BillingPct = 0.60m, DurationValue = 30m, DurationUnit = DurationUnit.DAYS },
                        new ForecastMilestone { Id = Guid.NewGuid(), SlotOrder = 2, BillingPct = 0.40m, DurationValue = 2m, DurationUnit = DurationUnit.MONTHS }
                    ]
                }
            ]
        };

        var pnl = engine.ComputeForecastPnl(forecast);

        // BR-08: UNASSIGNED ignored (500k*12 excluded)
        pnl.TotalCogsResources.Should().Be(200_000m * 12m);
        // BR-09: GA staff (100k*12) + GA line (50k) counted once at country level, never in project COGS
        pnl.TotalGa.Should().Be(1_250_000m);
        pnl.TotalGrossProfit.Should().Be(5_000_000m - 2_400_000m);
        pnl.TotalNetProfit.Should().Be(5_000_000m - 2_400_000m - 1_250_000m - 15_000m);

        // BR-16 / BR-18: 51-account breakdown equals TotalDirectCogsAndMisc and unmatched Misc rolls to 2041
        var pm = engine.ComputeProjectMetrics(forecast.ProjectLines.First(), 0.18m, [200_000m, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]);
        pm.Qb51Breakdown["2041"][0].Should().Be(5_000m);
        pm.Qb51Breakdown["2004"][0].Should().Be(10_000m);

        // BR-10: Milestones sum to 100%
        engine.ValidateMilestonesSumTo100(forecast.ProjectLines.First().Milestones).Should().BeTrue();
        engine.ValidateMilestonesSumTo100([new ForecastMilestone { BillingPct = 0.5m }]).Should().BeFalse();
    }

    [Fact]
    public void ComputeProjectBillingAndCashInflow_ShouldMatchSpecSection55ForT1AndT2()
    {
        var engine = new FinanceEngine();
        var project = new Project
        {
            Id = Guid.NewGuid(),
            Code = "P-CASH",
            OpeningAccountsReceivableLocal = 1_000_000m,
            OpeningAccruedRevenueLocal = 0m
        };

        var lineT1 = new ForecastProjectLine
        {
            ProjectId = project.Id,
            PaymentTermsValue = 1m,
            PaymentTermsUnit = DurationUnit.MONTHS,
            SiteTypes = [new ForecastSiteType { UnitPriceLocal = 100_000m, M01 = 1m }],
            Milestones = [new ForecastMilestone { SlotOrder = 1, BillingPct = 1.0m, DurationValue = 0m, DurationUnit = DurationUnit.MONTHS }]
        };

        var resT1 = engine.ComputeProjectBillingAndCashInflow(lineT1, project, vatRate: 0.18m, whtRate: 0.03m);
        resT1.CashInflowLocal[0].Should().Be(1_000_000m - 3_000m); // OpenAR - WHT[0]
        resT1.CashInflowLocal[1].Should().Be(118_000m - 3_000m);   // AR[0] - WHT[0]

        var lineT2 = new ForecastProjectLine
        {
            ProjectId = project.Id,
            PaymentTermsValue = 2m,
            PaymentTermsUnit = DurationUnit.MONTHS,
            SiteTypes = lineT1.SiteTypes,
            Milestones = lineT1.Milestones
        };

        var resT2 = engine.ComputeProjectBillingAndCashInflow(lineT2, project, vatRate: 0.18m, whtRate: 0.03m);
        resT2.CashInflowLocal[0].Should().Be(0m);
        resT2.CashInflowLocal[1].Should().Be(1_000_000m - 3_000m); // OpenAR - WHT[0]
        resT2.CashInflowLocal[2].Should().Be(0m);
        resT2.CashInflowLocal[3].Should().Be(118_000m);            // AR[0] - WHT[2]
    }
}
