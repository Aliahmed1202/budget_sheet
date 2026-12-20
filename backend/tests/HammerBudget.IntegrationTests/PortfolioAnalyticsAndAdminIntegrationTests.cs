using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using HammerBudget.Application.Analytics;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using HammerBudget.Infrastructure.Persistence.Seeding;
using Microsoft.Extensions.DependencyInjection;

namespace HammerBudget.IntegrationTests;

[Collection("SqlServerIntegration")]
public class PortfolioAnalyticsAndAdminIntegrationTests
{
    private readonly SqlServerWebApplicationFactory _factory;

    public PortfolioAnalyticsAndAdminIntegrationTests(SqlServerWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Analytics_BoardPortfolio_Approvals_FinancialAnalysis_And_AdminEndpoints_ShouldWork()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var audit = scope.ServiceProvider.GetRequiredService<IAuditService>();
            await new Benin2026DataSeeder(db, audit).SeedAsync();
        }

        using var hbClient = await _factory.CreateAuthenticatedClientAsync(UserRole.HIGH_BOARD, null);
        using var mgrClient = await _factory.CreateAuthenticatedClientAsync(UserRole.COUNTRY_MANAGER, "BJ");
        using var adminClient = await _factory.CreateAuthenticatedClientAsync(UserRole.SYSTEM_ADMIN, null);

        // 1. High Board loads consolidated USD portfolio; Country Manager gets 403
        var portfolio = await hbClient.GetFromJsonAsync<BoardPortfolioDto>("/api/v1/analytics/board/portfolio?fiscalYear=2026");
        portfolio.Should().NotBeNull();
        portfolio!.Countries.Should().HaveCountGreaterThanOrEqualTo(11);
        portfolio.TotalSalesUsd.Should().BeGreaterThan(4_000_000m);

        var mgrPortfolioAttempt = await mgrClient.GetAsync("/api/v1/analytics/board/portfolio?fiscalYear=2026");
        mgrPortfolioAttempt.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 2. High Board loads unified approvals queue
        var queue = await hbClient.GetFromJsonAsync<BoardApprovalsQueueDto>("/api/v1/analytics/board/approvals?fiscalYear=2026");
        queue.Should().NotBeNull();

        // 3. BR-01 & BR-20: Country Manager (BJ) can view BJ USD analysis, but gets 403 on SN
        var bjAnalysis = await mgrClient.GetFromJsonAsync<AnalysisWorkspaceDto>("/api/v1/analytics/financial?countryCode=BJ&fiscalYear=2026&inUsd=true");
        bjAnalysis.Should().NotBeNull();
        bjAnalysis!.InUsd.Should().BeTrue();
        bjAnalysis.MonthlySeries.Should().HaveCount(12);

        var snAttempt = await mgrClient.GetAsync("/api/v1/analytics/financial?countryCode=SN&fiscalYear=2026&inUsd=false");
        snAttempt.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 4. System Admin updates Tax & FX rate, queries Audit Events, and verifies hash chain
        var fxRes = await adminClient.PutAsJsonAsync("/api/v1/admin/reference/tax-fx/TG/2026", new { fxRateToUsd = 605m, vatRate = 0.18m, whtRate = 0.03m });
        fxRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var eventsRes = await adminClient.GetAsync("/api/v1/admin/audit/events?take=10");
        eventsRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var verifyRes = await adminClient.GetFromJsonAsync<AuditIntegrityResult>("/api/v1/admin/audit/verify");
        verifyRes.Should().NotBeNull();
        verifyRes!.IsValid.Should().BeTrue();
    }
}
