using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Forecasts;
using HammerBudget.Application.MonthlyClose;
using HammerBudget.Domain.Enums;

namespace HammerBudget.IntegrationTests;

[Collection("SqlServerIntegration")]
public class MonthlyCloseIntegrationTests
{
    private readonly SqlServerWebApplicationFactory _factory;

    public MonthlyCloseIntegrationTests(SqlServerWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task MonthlyClose_ReconciliationGate_Lock_And_PostCloseAdjustments_ShouldWork()
    {
        // Use SN (Senegal) to stay isolated from BJ, CI, and TG tests
        using var hrClient = await _factory.CreateAuthenticatedClientAsync(UserRole.COUNTRY_HR, "SN");
        using var finClient = await _factory.CreateAuthenticatedClientAsync(UserRole.COUNTRY_FINANCE, "SN");
        using var hbClient = await _factory.CreateAuthenticatedClientAsync(UserRole.HIGH_BOARD, null);

        // 1. COUNTRY_HR receives 403 on Monthly Close
        var hrAttempt = await hrClient.GetAsync("/api/v1/monthly-close/SN/2026/1");
        hrAttempt.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 2. Finance loads SN 2026 Month 1 and saves conflicting ERP vs QuickBooks SALES actuals
        var ws = await finClient.GetFromJsonAsync<MonthlyCloseWorkspaceDto>("/api/v1/monthly-close/SN/2026/1");
        ws.Should().NotBeNull();

        var saveRes = await finClient.PutAsJsonAsync($"/api/v1/monthly-close/{ws!.Id}/actuals", new SaveActualsRequest(
        [
            new UpsertActualsRecordInput(null, null, ActualsSourceSystem.ERP, "20201", FinancialMetricCategory.SALES, 10_000_000m, "ERP-INV-1"),
            new UpsertActualsRecordInput(null, null, ActualsSourceSystem.QUICKBOOKS, "20201", FinancialMetricCategory.SALES, 9_500_000m, "QB-INV-1")
        ]));
        saveRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Run reconciliation -> creates OPEN ERROR exception
        var recRes = await finClient.PostAsync($"/api/v1/monthly-close/{ws.Id}/reconcile", null);
        recRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var reconciled = await recRes.Content.ReadFromJsonAsync<MonthlyCloseWorkspaceDto>();
        reconciled!.OpenErrorCount.Should().BeGreaterThan(0);
        Guid exId = reconciled.Exceptions.First(e => e.Status == ExceptionStatus.OPEN).Id;

        // 3. BR-21: Submit returns 422 while OPEN ERROR exists
        var blockedSubmit = await finClient.PostAsync($"/api/v1/monthly-close/{ws.Id}/submit", null);
        blockedSubmit.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // Resolve exception with note -> Submit succeeds
        var resolveRes = await finClient.PostAsJsonAsync($"/api/v1/monthly-close/exceptions/{exId}/resolve",
            new ResolveExceptionRequest(ExceptionStatus.RESOLVED, "Timing difference verified with bank statement"));
        resolveRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var submitRes = await finClient.PostAsync($"/api/v1/monthly-close/{ws.Id}/submit", null);
        submitRes.StatusCode.Should().Be(HttpStatusCode.OK);
        (await submitRes.Content.ReadFromJsonAsync<MonthlyCloseWorkspaceDto>())!.Status.Should().Be(MonthlyCloseStatus.SUBMITTED);

        // 4. BR-22: Post-Close Adjustment before lock returns 422
        var adjBeforeLock = await finClient.PostAsJsonAsync($"/api/v1/monthly-close/{ws.Id}/adjustments",
            new CreatePostCloseAdjustmentRequest(null, "20201", FinancialMetricCategory.GA, 50_000m, "Late utility bill"));
        adjBeforeLock.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // 5. BR-04: High Board return without comments returns 422; approval sets APPROVED_LOCKED
        var badReturn = await hbClient.PostAsJsonAsync($"/api/v1/monthly-close/{ws.Id}/review",
            new ReviewDecisionRequest(false, " "));
        badReturn.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var approveClose = await hbClient.PostAsJsonAsync($"/api/v1/monthly-close/{ws.Id}/review",
            new ReviewDecisionRequest(true, "Approved January close"));
        approveClose.StatusCode.Should().Be(HttpStatusCode.OK);
        (await approveClose.Content.ReadFromJsonAsync<MonthlyCloseWorkspaceDto>())!.Status.Should().Be(MonthlyCloseStatus.APPROVED_LOCKED);

        // 6. BR-22: Post-Close Adjustment succeeds after lock and High Board approves -> APPROVED_NEXT_PERIOD
        var createAdj = await finClient.PostAsJsonAsync($"/api/v1/monthly-close/{ws.Id}/adjustments",
            new CreatePostCloseAdjustmentRequest(null, "20201", FinancialMetricCategory.GA, 50_000m, "Late utility bill"));
        createAdj.StatusCode.Should().Be(HttpStatusCode.OK);
        var createdAdj = await createAdj.Content.ReadFromJsonAsync<PostCloseAdjustmentDto>();
        createdAdj!.Status.Should().Be(PostCloseAdjustmentStatus.PENDING);

        var approveAdj = await hbClient.PostAsJsonAsync($"/api/v1/monthly-close/adjustments/{createdAdj.Id}/review",
            new ReviewDecisionRequest(true, "Carry forward to February"));
        approveAdj.StatusCode.Should().Be(HttpStatusCode.OK);
        (await approveAdj.Content.ReadFromJsonAsync<PostCloseAdjustmentDto>())!.Status.Should().Be(PostCloseAdjustmentStatus.APPROVED_NEXT_PERIOD);
    }
}
