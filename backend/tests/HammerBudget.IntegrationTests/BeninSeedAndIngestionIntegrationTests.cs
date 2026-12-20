using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Ingestion;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using HammerBudget.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HammerBudget.IntegrationTests;

[Collection("SqlServerIntegration")]
public class BeninSeedAndIngestionIntegrationTests
{
    private readonly SqlServerWebApplicationFactory _factory;

    public BeninSeedAndIngestionIntegrationTests(SqlServerWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Benin2026Seeder_ShouldBeIdempotent_And_ImportsEndpointsShouldCommitAndRollback()
    {
        // 1. Run Benin2026DataSeeder twice against real SQL Server 2019
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var audit = scope.ServiceProvider.GetRequiredService<IAuditService>();
            var seeder = new Benin2026DataSeeder(db, audit);

            bool first = await seeder.SeedAsync();
            first.Should().BeTrue();

            bool second = await seeder.SeedAsync();
            second.Should().BeFalse();

            (await db.Projects.IgnoreQueryFilters().CountAsync(p => p.CountryCode == "BJ")).Should().Be(14);
            (await db.ForecastResourceLines.IgnoreQueryFilters().CountAsync()).Should().Be(215);
            (await db.ForecastGaLines.IgnoreQueryFilters().CountAsync()).Should().Be(28);
            (await db.AnnualForecasts.IgnoreQueryFilters().CountAsync(f => f.FiscalYear == 2026)).Should().Be(11);
        }

        // 2. Authenticate as a Country HR user (SN) and test template + manual batch + rollback
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            DateTimeOffset now = DateTimeOffset.UtcNow;

            if (!await db.Users.AnyAsync(u => u.NormalizedEmail == "HR.SN.M4@HAMMER.EXAMPLE"))
            {
                db.Users.Add(new User
                {
                    Id = Guid.NewGuid(),
                    FullName = "Senegal HR M4",
                    Email = "hr.sn.m4@hammer.example",
                    NormalizedEmail = "HR.SN.M4@HAMMER.EXAMPLE",
                    Role = UserRole.COUNTRY_HR,
                    CountryCode = "SN",
                    Status = UserStatus.ACTIVE,
                    AuthProvider = AuthProvider.LOCAL,
                    PasswordHash = hasher.HashPassword("Sn_Hr_Strong_2026!"),
                    CreatedBy = "TEST",
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                });
                await db.SaveChangesAsync();
            }
        }

        using var client = _factory.CreateClient();
        var loginRes = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("hr.sn.m4@hammer.example", "Sn_Hr_Strong_2026!"));
        loginRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var loginBody = await loginRes.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginBody!.AccessToken);

        // Download .xlsx template
        var tplRes = await client.GetAsync("/api/v1/imports/templates/HR_STAFF");
        tplRes.StatusCode.Should().Be(HttpStatusCode.OK);
        byte[] xlsxBytes = await tplRes.Content.ReadAsByteArrayAsync();
        xlsxBytes.Length.Should().BeGreaterThan(1000);

        // Dry-run manual batch -> Commit -> Rollback
        var dryRes = await client.PostAsJsonAsync("/api/v1/imports/manual-batch", new IngestionDryRunRequest(
            "SN", 2026, DatasetNames.HrStaff, DataSourceChannel.MANUAL, IngestionMode.APPEND,
            [
                new()
                {
                    ["EmployeeId"] = "SN-EMP-1",
                    ["FullName"] = "Amadou Diallo",
                    ["Position"] = "Rigger",
                    ["NetSalaryLocal"] = "250000"
                }
            ]));
        dryRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var dryBody = await dryRes.Content.ReadFromJsonAsync<IngestionDryRunResult>();
        dryBody!.ValidRows.Should().Be(1);

        var commitRes = await client.PostAsJsonAsync($"/api/v1/imports/{dryBody.BatchId}/commit", new IngestionCommitRequest(false));
        commitRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var commitBody = await commitRes.Content.ReadFromJsonAsync<IngestionCommitResult>();
        commitBody!.CreatedCount.Should().Be(1);

        var rollbackRes = await client.PostAsync($"/api/v1/imports/{dryBody.BatchId}/rollback", null);
        rollbackRes.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
