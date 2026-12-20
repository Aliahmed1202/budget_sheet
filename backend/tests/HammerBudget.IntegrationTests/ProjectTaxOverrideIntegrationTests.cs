using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Forecasts;
using HammerBudget.Application.ProjectTax;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using HammerBudget.Infrastructure.Persistence.Seeding;
using Microsoft.Extensions.DependencyInjection;

namespace HammerBudget.IntegrationTests;

[Collection("SqlServerIntegration")]
public class ProjectTaxOverrideIntegrationTests
{
    private readonly SqlServerWebApplicationFactory _factory;

    public ProjectTaxOverrideIntegrationTests(SqlServerWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ProjectTaxOverride_Request_ReviewGate_And_Recalculation_ShouldWork()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var audit = scope.ServiceProvider.GetRequiredService<IAuditService>();
            await new Benin2026DataSeeder(db, audit).SeedAsync();
        }

        using var mgrClient = await _factory.CreateAuthenticatedClientAsync(UserRole.COUNTRY_MANAGER, "BJ");
        using var hbClient = await _factory.CreateAuthenticatedClientAsync(UserRole.HIGH_BOARD, null);
        using var adminClient = await _factory.CreateAuthenticatedClientAsync(UserRole.SYSTEM_ADMIN, null);

        var ws = await mgrClient.GetFromJsonAsync<ForecastWorkspaceDto>("/api/v1/forecasts/BJ/2026");
        ws.Should().NotBeNull();
        var project10 = ws!.Projects.First(p => p.Code == "BENIN-10");

        // 1. Country Manager requests VAT=0.00, WHT=0.05 for BENIN-10
        var createRes = await mgrClient.PostAsJsonAsync("/api/v1/project-tax-overrides",
            new CreateProjectTaxOverrideRequest(project10.Id, 0.00m, 0.05m, "Tax-exempt telecom contract for Project 10"));
        createRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var created = await createRes.Content.ReadFromJsonAsync<ProjectTaxOverrideDto>();
        created!.Status.Should().Be(ChangeRequestStatus.PENDING);

        // 2. Country Manager cannot self-approve (403)
        var selfApprove = await mgrClient.PostAsJsonAsync($"/api/v1/project-tax-overrides/{created.Id}/review",
            new ReviewDecisionRequest(true, "Self approve"));
        selfApprove.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 3. Return without comment fails with 422 (BR-04)
        var badReturn = await hbClient.PostAsJsonAsync($"/api/v1/project-tax-overrides/{created.Id}/review",
            new ReviewDecisionRequest(false, ""));
        badReturn.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // 4. High Board (or System Admin) approves -> updates Project.VatRateOverride & WhtRateOverride
        var approveRes = await adminClient.PostAsJsonAsync($"/api/v1/project-tax-overrides/{created.Id}/review",
            new ReviewDecisionRequest(true, "Approved per tax exemption certificate"));
        approveRes.StatusCode.Should().Be(HttpStatusCode.OK);
        (await approveRes.Content.ReadFromJsonAsync<ProjectTaxOverrideDto>())!.Status.Should().Be(ChangeRequestStatus.APPROVED);

        // 5. Workspace reflects updated Project 10 override and recalculated WHT Payable (5% of invoicing)
        var updatedWs = await mgrClient.GetFromJsonAsync<ForecastWorkspaceDto>("/api/v1/forecasts/BJ/2026");
        var updatedP10 = updatedWs!.Projects.First(p => p.Id == project10.Id);
        updatedP10.VatRateOverride.Should().Be(0.00m);
        updatedP10.WhtRateOverride.Should().Be(0.05m);

        var inv = updatedWs.ProjectInvoicingByProjectId[project10.Id];
        inv.WhtPayableLocal[0].Should().BeApproximately(inv.TotalInvoicingBeforeVatLocal[0] * 0.05m, 0.01m);
    }
}
