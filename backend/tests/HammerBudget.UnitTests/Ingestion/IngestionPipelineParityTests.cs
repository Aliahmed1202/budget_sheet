using FluentAssertions;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Ingestion;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Ingestion;
using HammerBudget.Infrastructure.Persistence;
using HammerBudget.Infrastructure.Persistence.Seeding;
using HammerBudget.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.UnitTests.Ingestion;

public class IngestionPipelineParityTests
{
    private sealed class StubCurrentUser : ICurrentUserService
    {
        public Guid? UserId { get; init; }
        public string? Email { get; init; }
        public string? FullName { get; init; }
        public UserRole? Role { get; init; }
        public string? CountryCode { get; init; }
        public Guid? SessionId => null;
        public bool IsAuthenticated => true;
        public bool IsGlobalScope => Role is UserRole.HIGH_BOARD or UserRole.SYSTEM_ADMIN;
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "UnitTest";
        public string? CorrelationId => "corr-1";
    }

    private static async Task<AppDbContext> CreateSeededContextAsync(string dbName, ICurrentUserService user)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        var db = new AppDbContext(options, user);
        await new ReferenceDataSeeder(db).SeedAsync();
        return db;
    }

    [Fact]
    public async Task Manual_Excel_And_Integration_ShouldProduceIdenticalStoredDataAndAuditSemantics()
    {
        var hrUser = new StubCurrentUser
        {
            UserId = Guid.NewGuid(), Email = "hr.bj@hammer.example", FullName = "Benin HR",
            Role = UserRole.COUNTRY_HR, CountryCode = "BJ"
        };

        var rows = new List<Dictionary<string, string?>>
        {
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["EmployeeId"] = "EMP-9001",
                ["FullName"] = "Kossi Mensah",
                ["Position"] = "Field Engineer",
                ["StartMonth"] = "0",
                ["EndMonth"] = "11",
                ["NetSalaryLocal"] = "350000",
                ["SalaryTaxLocal"] = "45000",
                ["SocInsEmpLocal"] = "12000",
                ["SocInsCoLocal"] = "55000"
            }
        };

        var results = new List<(DataSourceChannel Channel, ForecastResourceLine Stored)>();
        foreach (var channel in new[] { DataSourceChannel.MANUAL, DataSourceChannel.EXCEL, DataSourceChannel.INTEGRATION })
        {
            await using var db = await CreateSeededContextAsync(Guid.NewGuid().ToString("N"), hrUser);
            var pipeline = new IngestionPipeline(db, hrUser, new AuditService(db, hrUser));

            var dry = await pipeline.DryRunAsync(new IngestionDryRunRequest(
                "BJ", 2026, DatasetNames.HrStaff, channel, IngestionMode.APPEND, rows));
            dry.Succeeded.Should().BeTrue();
            dry.Data!.ErrorRows.Should().Be(0);

            var commit = await pipeline.CommitAsync(dry.Data.BatchId, new IngestionCommitRequest(false));
            commit.Succeeded.Should().BeTrue();
            commit.Data!.CreatedCount.Should().Be(1);

            var stored = await db.ForecastResourceLines.SingleAsync(r => r.EmployeeId == "EMP-9001");
            results.Add((channel, stored));

            // Audit event recorded identically
            (await db.AuditEvents.AnyAsync(a => a.Action == "INGESTION_COMMITTED")).Should().BeTrue();
        }

        // Identical financial fields and BR-08 UNASSIGNED enforcement across all 3 channels
        foreach (var (ch, s) in results)
        {
            s.AllocationType.Should().Be(ResourceAllocationType.UNASSIGNED, $"channel {ch} must enforce BR-08");
            s.NetSalaryLocal.Should().Be(350000m);
            s.SalaryTaxLocal.Should().Be(45000m);
            s.Source.Should().Be(ch);
        }
    }

    [Fact]
    public async Task AllChannels_ShouldRejectLockedForecast_WrongCountry_HrScope_AndMilestoneNot100()
    {
        var managerBj = new StubCurrentUser
        {
            UserId = Guid.NewGuid(), Email = "mgr.bj@hammer.example", Role = UserRole.COUNTRY_MANAGER, CountryCode = "BJ"
        };

        await using var db = await CreateSeededContextAsync(Guid.NewGuid().ToString("N"), managerBj);
        db.AnnualForecasts.Add(new AnnualForecast
        {
            Id = Guid.NewGuid(), CountryCode = "BJ", FiscalYear = 2026, Status = ForecastStatus.APPROVED_LOCKED
        });
        await db.SaveChangesAsync();

        var pipeline = new IngestionPipeline(db, managerBj, new AuditService(db, managerBj));

        // 1. Locked forecast rejected across Manual, Excel, Integration
        foreach (var ch in new[] { DataSourceChannel.MANUAL, DataSourceChannel.EXCEL, DataSourceChannel.INTEGRATION })
        {
            var lockedRes = await pipeline.DryRunAsync(new IngestionDryRunRequest(
                "BJ", 2026, DatasetNames.Projects, ch, IngestionMode.APPEND,
                [new() { ["Code"] = "P1", ["Name"] = "Proj 1" }]));
            lockedRes.StatusCode.Should().Be(409);
        }

        // 2. Wrong country rejected (BR-01)
        var wrongCountry = await pipeline.DryRunAsync(new IngestionDryRunRequest(
            "SN", 2026, DatasetNames.Projects, DataSourceChannel.EXCEL, IngestionMode.APPEND,
            [new() { ["Code"] = "P1", ["Name"] = "Proj 1" }]));
        wrongCountry.StatusCode.Should().Be(403);

        // 3. BR-10 Milestone != 100% rejected
        var badMs = await pipeline.DryRunAsync(new IngestionDryRunRequest(
            "BJ", 2027, DatasetNames.Milestones, DataSourceChannel.INTEGRATION, IngestionMode.APPEND,
            [
                new() { ["ProjectCode"] = "P1", ["BillingPct"] = "0.40" },
                new() { ["ProjectCode"] = "P1", ["BillingPct"] = "0.40" }
            ]));
        badMs.Succeeded.Should().BeTrue();
        badMs.Data!.ErrorRows.Should().BeGreaterThan(0);

        // 4. BR-07 HR restricted to HR_STAFF
        var hrUser = new StubCurrentUser
        {
            UserId = Guid.NewGuid(), Email = "hr.bj@hammer.example", Role = UserRole.COUNTRY_HR, CountryCode = "BJ"
        };
        var hrPipeline = new IngestionPipeline(db, hrUser, new AuditService(db, hrUser));
        var hrForbidden = await hrPipeline.DryRunAsync(new IngestionDryRunRequest(
            "BJ", 2027, DatasetNames.Projects, DataSourceChannel.MANUAL, IngestionMode.APPEND,
            [new() { ["Code"] = "P1", ["Name"] = "Proj 1" }]));
        hrForbidden.StatusCode.Should().Be(403);
    }

    [Fact]
    public void ExcelTemplateService_ShouldGenerateValidXlsx_NeutralizeFormulas_AndRejectXlsm()
    {
        var svc = new ExcelTemplateService();
        byte[] templateBytes = svc.GenerateTemplateXlsx(DatasetNames.HrStaff);
        templateBytes.Length.Should().BeGreaterThan(1000);

        using var ms = new MemoryStream(templateBytes);
        var (rows, hash) = svc.ParseFile(ms, "template.xlsx", templateBytes.Length);
        rows.Should().BeEmpty();
        hash.Should().HaveLength(64);

        // Formula injection neutralization on CSV
        byte[] csvBytes = System.Text.Encoding.UTF8.GetBytes("EmployeeId,FullName,NetSalaryLocal\nE1,=cmd|calc,100000\n");
        using var csvMs = new MemoryStream(csvBytes);
        var (csvRows, _) = svc.ParseFile(csvMs, "staff.csv", csvBytes.Length);
        csvRows.Should().ContainSingle();
        csvRows[0]["FullName"].Should().Be("'=cmd|calc");

        // Reject .xlsm macro workbook
        using var xlsmMs = new MemoryStream(templateBytes);
        Action act = () => svc.ParseFile(xlsmMs, "evil.xlsm", templateBytes.Length);
        act.Should().Throw<InvalidOperationException>().WithMessage("*Macro*");
    }
}
