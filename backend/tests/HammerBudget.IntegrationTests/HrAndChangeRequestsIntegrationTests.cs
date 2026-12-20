using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using HammerBudget.Application.Auth;
using HammerBudget.Application.ChangeRequests;
using HammerBudget.Application.Forecasts;
using HammerBudget.Application.Hr;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HammerBudget.IntegrationTests;

[Collection("SqlServerIntegration")]
public class HrAndChangeRequestsIntegrationTests
{
    private readonly SqlServerWebApplicationFactory _factory;

    public HrAndChangeRequestsIntegrationTests(SqlServerWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task HrStaff_SeparationOfDuties_And_ChangeRequestVersioning_ShouldWork()
    {
        // Use TG (Togo) so this test is 100% isolated from BJ and CI user-management tests
        using var hrClient = await _factory.CreateAuthenticatedClientAsync(UserRole.COUNTRY_HR, "TG");
        using var mgrClient = await _factory.CreateAuthenticatedClientAsync(UserRole.COUNTRY_MANAGER, "TG");
        using var hbClient = await _factory.CreateAuthenticatedClientAsync(UserRole.HIGH_BOARD, null);

        // 1. BR-07: Country HR cannot access Annual Forecast endpoint
        var hrForecastAttempt = await hrClient.GetAsync("/api/v1/forecasts/TG/2026");
        hrForecastAttempt.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 2. HR loads TG 2026 workspace and adds a new staff member (BR-08: must default to UNASSIGNED)
        var initialHr = await hrClient.GetFromJsonAsync<HrStaffWorkspaceDto>("/api/v1/hr/TG/2026/staff");
        initialHr.Should().NotBeNull();

        var addStaffRes = await hrClient.PutAsJsonAsync("/api/v1/hr/TG/2026/staff", new SaveHrStaffRequest(
        [
            new UpsertHrStaffLineDto(null, "TG-001", "Awa Kone", "Site Engineer", 1, 12, 500_000m, 50_000m, 25_000m, 75_000m, 100_000m, 3, 0m, 1)
        ]));
        addStaffRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var afterAdd = await addStaffRes.Content.ReadFromJsonAsync<HrStaffWorkspaceDto>();
        afterAdd!.Staff.Should().ContainSingle(s => s.FullName == "Awa Kone" && s.AllocationType == ResourceAllocationType.UNASSIGNED);
        Guid staffId = afterAdd.Staff.First(s => s.FullName == "Awa Kone").Id;

        // 3. Assign the staff member to a project directly via DB (simulating Country Manager assignment) and verify HR salary edit preserves PROJECT allocation
        Guid projectId = Guid.NewGuid();
        Guid gaLineId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var proj = new Project
            {
                Id = projectId,
                CountryCode = "TG",
                Code = "TG-PRJ-01",
                Customer = "Togocom",
                Name = "Lome FTTH",
                Sector = "FTTH",
                QbCostCenter = "TG-FTTH",
                Status = ProjectStatus.ACTIVE
            };
            db.Projects.Add(proj);
            var line = await db.ForecastResourceLines.FirstAsync(r => r.Id == staffId);
            line.AllocationType = ResourceAllocationType.PROJECT;
            line.ProjectId = projectId;

            db.ForecastGaLines.Add(new ForecastGaLine
            {
                Id = gaLineId,
                ForecastId = afterAdd.ForecastId,
                Department = "Admin",
                Category = "Office Rent",
                QbAccountCode = "20201",
                M01 = 1_000_000m,
                M02 = 1_000_000m,
                Source = DataSourceChannel.MANUAL,
                ImportedBy = "test",
                ImportedAtUtc = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var editSalaryRes = await hrClient.PutAsJsonAsync("/api/v1/hr/TG/2026/staff", new SaveHrStaffRequest(
        [
            new UpsertHrStaffLineDto(staffId, "TG-001", "Awa Kone", "Senior Engineer", 1, 12, 600_000m, 60_000m, 30_000m, 90_000m, 100_000m, 3, 0m, 1)
        ]));
        editSalaryRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var afterEdit = await editSalaryRes.Content.ReadFromJsonAsync<HrStaffWorkspaceDto>();
        afterEdit!.Staff.Should().ContainSingle(s => s.Id == staffId && s.AllocationType == ResourceAllocationType.PROJECT && s.NetSalaryLocal == 600_000m);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var line = await db.ForecastResourceLines.AsNoTracking().FirstAsync(r => r.Id == staffId);
            line.ProjectId.Should().Be(projectId);
        }

        // 4. BR-05: Change request fails while forecast is still DRAFT, succeeds after APPROVED_LOCKED
        var crBeforeLock = await mgrClient.PostAsJsonAsync("/api/v1/change-requests", new CreateChangeRequestDto(
            afterAdd.ForecastId,
            "Increase rent",
            [new ProposedLineChangeInput(null, "GA_LINE", gaLineId.ToString(), 1, 1_000_000m, 1_250_000m)]));
        crBeforeLock.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // Transition CI 2026 forecast to APPROVED_LOCKED: Submit -> Manager Approve -> Board Approve
        (await mgrClient.PostAsync($"/api/v1/forecasts/{afterAdd.ForecastId}/submit", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await hbClient.PostAsJsonAsync($"/api/v1/forecasts/{afterAdd.ForecastId}/board-review", new ReviewDecisionRequest(true, "Locked for CR test"))).StatusCode.Should().Be(HttpStatusCode.OK);

        // Submit Change Request
        var crCreate = await mgrClient.PostAsJsonAsync("/api/v1/change-requests", new CreateChangeRequestDto(
            afterAdd.ForecastId,
            "Abidjan office lease renewal",
            [new ProposedLineChangeInput(null, "GA_LINE", gaLineId.ToString(), 1, 1_000_000m, 1_250_000m)]));
        crCreate.StatusCode.Should().Be(HttpStatusCode.OK);
        var createdCr = await crCreate.Content.ReadFromJsonAsync<ChangeRequestDto>();
        createdCr!.Status.Should().Be(ChangeRequestStatus.PENDING);

        // BR-04: Return without comments must fail with 422
        var badReturn = await hbClient.PostAsJsonAsync($"/api/v1/change-requests/{createdCr.Id}/review", new ReviewDecisionRequest(false, ""));
        badReturn.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // 5. BR-06: High Board approves CR -> Version bumps to 2, snapshot saved, GA M01 updated
        var approveCr = await hbClient.PostAsJsonAsync($"/api/v1/change-requests/{createdCr.Id}/review", new ReviewDecisionRequest(true, "Approved lease increase"));
        approveCr.StatusCode.Should().Be(HttpStatusCode.OK);
        var approvedCr = await approveCr.Content.ReadFromJsonAsync<ChangeRequestDto>();
        approvedCr!.Status.Should().Be(ChangeRequestStatus.APPROVED);

        var versions = await mgrClient.GetFromJsonAsync<List<ForecastVersionDto>>($"/api/v1/change-requests/forecast/{afterAdd.ForecastId}/versions");
        versions.Should().NotBeNull();
        versions!.Should().Contain(v => v.Version == 2);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var ga = await db.ForecastGaLines.AsNoTracking().FirstAsync(g => g.Id == gaLineId);
            ga.M01.Should().Be(1_250_000m);
        }
    }
}
