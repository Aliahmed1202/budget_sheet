using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Forecasts;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using HammerBudget.Infrastructure.Persistence.Seeding;
using Microsoft.Extensions.DependencyInjection;

namespace HammerBudget.IntegrationTests;

[Collection("SqlServerIntegration")]
public class ForecastWorkflowIntegrationTests
{
    private readonly SqlServerWebApplicationFactory _factory;

    public ForecastWorkflowIntegrationTests(SqlServerWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ForecastBuilder_BeninLoad_MilestoneGuard_Delegation_TwoStepApproval_And_Lock_ShouldWork()
    {
        // Ensure Benin 2026 is seeded
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var audit = scope.ServiceProvider.GetRequiredService<IAuditService>();
            await new Benin2026DataSeeder(db, audit).SeedAsync();
        }

        // Authenticate as BJ Manager, BJ Finance, and High Board using test-only JWT helper
        using var mgrClient = await _factory.CreateAuthenticatedClientAsync(UserRole.COUNTRY_MANAGER, "BJ");
        using var finClient = await _factory.CreateAuthenticatedClientAsync(UserRole.COUNTRY_FINANCE, "BJ");
        using var hbClient = await _factory.CreateAuthenticatedClientAsync(UserRole.HIGH_BOARD, null);

        // 1. Load Benin 2026 workspace
        var ws = await mgrClient.GetFromJsonAsync<ForecastWorkspaceDto>("/api/v1/forecasts/BJ/2026");
        ws.Should().NotBeNull();
        ws!.Projects.Should().HaveCount(14);
        ws.ResourceLines.Should().HaveCount(215);
        ws.GaLines.Should().HaveCount(28);
        ws.PnlSummary.TotalSales.Should().BeGreaterThan(2_600_000_000m);

        // 2. BR-10: Saving draft with milestone sum != 100% must return 422
        var badLine = ws.ProjectLines[0] with
        {
            Milestones = [new MilestoneDto(Guid.NewGuid(), 1, 0.80m, 30m, DurationUnit.DAYS)]
        };
        var badSave = await mgrClient.PutAsJsonAsync($"/api/v1/forecasts/{ws.Id}/draft",
            new SaveForecastDraftRequest(ws.RowVersionBase64, [badLine], [], ws.GaLines, ws.CashFlowInput));
        badSave.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // 3. Finance requests delegation -> Manager approves -> Manager blocked from editing (BR-02)
        var reqDel = await finClient.PostAsJsonAsync($"/api/v1/forecasts/{ws.Id}/finance-request", new FinanceDelegationRequestDto("Ready to fill"));
        reqDel.StatusCode.Should().Be(HttpStatusCode.OK);

        var respDel = await mgrClient.PostAsJsonAsync($"/api/v1/forecasts/{ws.Id}/finance-request/respond", new RespondDelegationRequest(true, "Go ahead"));
        respDel.StatusCode.Should().Be(HttpStatusCode.OK);
        var delegatedWs = await respDel.Content.ReadFromJsonAsync<ForecastWorkspaceDto>();
        delegatedWs!.AssignedPreparerRole.Should().Be(UserRole.COUNTRY_FINANCE);

        var mgrBlockedSave = await mgrClient.PutAsJsonAsync($"/api/v1/forecasts/{ws.Id}/draft",
            new SaveForecastDraftRequest(delegatedWs.RowVersionBase64, [], [], delegatedWs.GaLines, delegatedWs.CashFlowInput));
        mgrBlockedSave.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 4. BR-03: Finance submits -> PENDING_MANAGER_APPROVAL (not SUBMITTED)
        var finSub = await finClient.PostAsync($"/api/v1/forecasts/{ws.Id}/submit", null);
        finSub.StatusCode.Should().Be(HttpStatusCode.OK);
        (await finSub.Content.ReadFromJsonAsync<ForecastWorkspaceDto>())!.Status.Should().Be(ForecastStatus.PENDING_MANAGER_APPROVAL);

        // 5. BR-04: Manager return without comment -> 422; with comment -> DRAFT
        var badReturn = await mgrClient.PostAsJsonAsync($"/api/v1/forecasts/{ws.Id}/manager-review", new ReviewDecisionRequest(false, ""));
        badReturn.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var goodReturn = await mgrClient.PostAsJsonAsync($"/api/v1/forecasts/{ws.Id}/manager-review", new ReviewDecisionRequest(false, "Check Q2"));
        goodReturn.StatusCode.Should().Be(HttpStatusCode.OK);
        (await goodReturn.Content.ReadFromJsonAsync<ForecastWorkspaceDto>())!.Status.Should().Be(ForecastStatus.DRAFT);

        // 6. Finance resubmits -> Manager forwards to High Board -> High Board locks (BR-05)
        (await finClient.PostAsync($"/api/v1/forecasts/{ws.Id}/submit", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        var fwd = await mgrClient.PostAsJsonAsync($"/api/v1/forecasts/{ws.Id}/manager-review", new ReviewDecisionRequest(true, "Looks good"));
        fwd.StatusCode.Should().Be(HttpStatusCode.OK);
        (await fwd.Content.ReadFromJsonAsync<ForecastWorkspaceDto>())!.Status.Should().Be(ForecastStatus.SUBMITTED);

        var locked = await hbClient.PostAsJsonAsync($"/api/v1/forecasts/{ws.Id}/board-review", new ReviewDecisionRequest(true, "Approved"));
        locked.StatusCode.Should().Be(HttpStatusCode.OK);
        var lockedWs = await locked.Content.ReadFromJsonAsync<ForecastWorkspaceDto>();
        lockedWs!.Status.Should().Be(ForecastStatus.APPROVED_LOCKED);

        // BR-05: Direct draft edit on APPROVED_LOCKED returns 409 Conflict
        var postLockSave = await finClient.PutAsJsonAsync($"/api/v1/forecasts/{ws.Id}/draft",
            new SaveForecastDraftRequest(lockedWs.RowVersionBase64, [], [], lockedWs.GaLines, lockedWs.CashFlowInput));
        postLockSave.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }
}
