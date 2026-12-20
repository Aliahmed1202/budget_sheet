using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Users;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using HammerBudget.Infrastructure.Security;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HammerBudget.IntegrationTests;

[Collection("SqlServerIntegration")]
public class UserManagementIntegrationTests
{
    private readonly SqlServerWebApplicationFactory _factory;

    public UserManagementIntegrationTests(SqlServerWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task UserManagement_AdminAndCountryManagerBoundaries_And_SessionRevocation_ShouldBeEnforced()
    {
        // Seed initial System Admin directly so we can test /api/v1/users as SYSTEM_ADMIN
        Guid adminId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            DateTimeOffset now = DateTimeOffset.UtcNow;

            db.Users.Add(new User
            {
                Id = adminId,
                FullName = "Root Admin",
                Email = "root.admin@hammer.example",
                NormalizedEmail = "ROOT.ADMIN@HAMMER.EXAMPLE",
                Role = UserRole.SYSTEM_ADMIN,
                CountryCode = null,
                Status = UserStatus.ACTIVE,
                AuthProvider = AuthProvider.LOCAL,
                PasswordHash = hasher.HashPassword("Root_Admin_P@ss_2026!"),
                MfaEnabled = false,
                MfaEnforced = false,
                CreatedBy = "TEST",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            });
            await db.SaveChangesAsync();
        }

        using var adminClient = _factory.CreateClient();
        var adminLogin = await adminClient.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("root.admin@hammer.example", "Root_Admin_P@ss_2026!"));
        adminLogin.StatusCode.Should().Be(HttpStatusCode.OK);
        var adminAuth = await adminLogin.Content.ReadFromJsonAsync<LoginResponse>();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);

        // 1. Admin creates Ivory Coast (CI) Country Manager, CI Finance, Senegal Finance, CI HR
        var ciMgrRes = await adminClient.PostAsJsonAsync("/api/v1/users",
            new CreateUserRequest("CI Manager", "mgr.ci@hammer.example", UserRole.COUNTRY_MANAGER, "CI", AuthProvider.ENTRA, false));
        ciMgrRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var bjMgr = await ciMgrRes.Content.ReadFromJsonAsync<UserSummaryDto>();

        // Duplicate active Country Manager for CI must return 409 Conflict
        var dupMgrRes = await adminClient.PostAsJsonAsync("/api/v1/users",
            new CreateUserRequest("CI Manager 2", "mgr2.ci@hammer.example", UserRole.COUNTRY_MANAGER, "CI", AuthProvider.LOCAL, false));
        dupMgrRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var bjFinRes = await adminClient.PostAsJsonAsync("/api/v1/users",
            new CreateUserRequest("=cmd|calc", "fin.ci@hammer.example", UserRole.COUNTRY_FINANCE, "CI", AuthProvider.LOCAL, false));
        bjFinRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var bjFin = await bjFinRes.Content.ReadFromJsonAsync<UserSummaryDto>();

        var snFinRes = await adminClient.PostAsJsonAsync("/api/v1/users",
            new CreateUserRequest("Senegal Finance", "fin.sn@hammer.example", UserRole.COUNTRY_FINANCE, "SN", AuthProvider.LOCAL, false));
        snFinRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var snFin = await snFinRes.Content.ReadFromJsonAsync<UserSummaryDto>();

        // Admin self-deactivation & last-admin deactivation must return 409 Conflict
        var selfDeact = await adminClient.PostAsJsonAsync($"/api/v1/users/{adminId}/deactivate", new UserActionReasonRequest("self"));
        selfDeact.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 2. Sign in as CI Country Manager via Entra fake
        _factory.EntraClient.ValidCodes["ci-mgr-code"] = new EntraIdentity("oid-ci-mgr", "mgr.ci@hammer.example", "CI Manager");
        using var mgrClient = _factory.CreateClient();
        var mgrLogin = await mgrClient.PostAsJsonAsync("/api/v1/auth/entra/callback", new EntraCallbackRequest("ci-mgr-code", "verifier-123"));
        mgrLogin.StatusCode.Should().Be(HttpStatusCode.OK);
        var mgrAuth = await mgrLogin.Content.ReadFromJsonAsync<LoginResponse>();
        mgrClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", mgrAuth!.AccessToken);

        // Country Manager sees ONLY CI Finance/HR (not Senegal, not Managers, not Admins)
        var mgrList = await mgrClient.GetFromJsonAsync<PagedResult<UserSummaryDto>>("/api/v1/users");
        mgrList!.Items.Should().ContainSingle(u => u.Id == bjFin!.Id);
        mgrList.Items.Should().NotContain(u => u.Id == snFin!.Id || u.Id == bjMgr!.Id || u.Id == adminId);

        // Horizontal boundary: CI Manager cannot view or deactivate Senegal Finance (403)
        (await mgrClient.GetAsync($"/api/v1/users/{snFin!.Id}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await mgrClient.PostAsJsonAsync($"/api/v1/users/{snFin.Id}/deactivate", new UserActionReasonRequest("cross-country")))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await mgrClient.PostAsJsonAsync("/api/v1/users",
            new CreateUserRequest("SN HR", "hr.sn@hammer.example", UserRole.COUNTRY_HR, "SN", AuthProvider.LOCAL, false)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Vertical boundary: CI Manager cannot create Manager/HighBoard/Admin or elevate role (403)
        (await mgrClient.PostAsJsonAsync("/api/v1/users",
            new CreateUserRequest("Other Mgr", "mgr.tg@hammer.example", UserRole.COUNTRY_MANAGER, "TG", AuthProvider.LOCAL, false)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await mgrClient.PutAsJsonAsync($"/api/v1/users/{bjFin!.Id}",
            new UpdateUserRequest("Elevated", UserRole.COUNTRY_MANAGER, "CI", false, "Escalate", bjFin.RowVersionBase64)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Country Manager CAN create CI HR
        var bjHrRes = await mgrClient.PostAsJsonAsync("/api/v1/users",
            new CreateUserRequest("CI HR", "hr.ci@hammer.example", UserRole.COUNTRY_HR, "CI", AuthProvider.LOCAL, false));
        bjHrRes.StatusCode.Should().Be(HttpStatusCode.Created);

        // 3. Activate CI Finance with password, log in, then deactivate -> refresh token must immediately fail (401)
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var u = await db.Users.FirstAsync(x => x.Id == bjFin.Id);
            u.PasswordHash = hasher.HashPassword("Ci_Finance_Strong_2026!");
            u.Status = UserStatus.ACTIVE;
            await db.SaveChangesAsync();
        }

        using var finClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var finLogin = await finClient.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("fin.ci@hammer.example", "Ci_Finance_Strong_2026!"));
        finLogin.StatusCode.Should().Be(HttpStatusCode.OK);
        var finAuth = await finLogin.Content.ReadFromJsonAsync<LoginResponse>();
        finClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", finAuth!.AccessToken);

        // Negative role test: COUNTRY_FINANCE gets 403 on /api/v1/users
        (await finClient.GetAsync("/api/v1/users")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Benin Manager deactivates Benin Finance
        var deactRes = await mgrClient.PostAsJsonAsync($"/api/v1/users/{bjFin.Id}/deactivate", new UserActionReasonRequest("Offboarded"));
        deactRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Deactivated user's refresh token must be immediately rejected (401)
        using var refreshReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        refreshReq.Headers.Add("X-Requested-With", "HammerBudget");
        (await finClient.SendAsync(refreshReq)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 4. CSV export neutralizes formula injection (=cmd)
        var csvRes = await adminClient.GetAsync("/api/v1/users/export.csv");
        csvRes.StatusCode.Should().Be(HttpStatusCode.OK);
        string csv = await csvRes.Content.ReadAsStringAsync();
        csv.Should().Contain("\"'=cmd|calc\"");
    }
}
