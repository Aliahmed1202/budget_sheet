using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using HammerBudget.Infrastructure.Security;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HammerBudget.IntegrationTests;

public class AuthAndSecurityIntegrationTests : IClassFixture<SqlServerWebApplicationFactory>
{
    private readonly SqlServerWebApplicationFactory _factory;

    public AuthAndSecurityIntegrationTests(SqlServerWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Bootstrap_Login_PasswordChange_Mfa_RefreshReuse_And_AuditVerify_ShouldWorkEndToEnd()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });

        // 1. Bootstrap initial admin
        using (var scope = _factory.Services.CreateScope())
        {
            var bootstrap = scope.ServiceProvider.GetRequiredService<AdminBootstrapService>();
            var (ok, _) = await bootstrap.BootstrapAsync("sysadmin@hammer.example", "System Admin", "Initial_Admin_P@ss_2026!");
            ok.Should().BeTrue();

            // Second bootstrap must be rejected
            var (secondOk, _) = await bootstrap.BootstrapAsync("other@hammer.example", "Other Admin", "Another_Admin_P@ss_2026!");
            secondOk.Should().BeFalse();
        }

        // 2. Login as bootstrapped admin -> MustChangePassword + RequiresMfaSetup
        var loginRes = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("sysadmin@hammer.example", "Initial_Admin_P@ss_2026!"));
        loginRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var loginBody = await loginRes.Content.ReadFromJsonAsync<LoginResponse>();
        loginBody.Should().NotBeNull();
        loginBody!.MustChangePassword.Should().BeTrue();
        loginBody.RequiresMfaSetup.Should().BeTrue();
        loginBody.AccessToken.Should().NotBeNullOrWhiteSpace();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginBody.AccessToken);

        // 3. Change password
        var chgRes = await client.PostAsJsonAsync("/api/v1/auth/password/change", new ChangePasswordRequest("Initial_Admin_P@ss_2026!", "Rotated_Admin_P@ss_2026!"));
        chgRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // 4. Setup & Confirm TOTP MFA
        var setupRes = await client.PostAsync("/api/v1/auth/mfa/setup", null);
        setupRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var setupBody = await setupRes.Content.ReadFromJsonAsync<MfaSetupResponse>();
        string totpCode = TotpService.ComputeTotpForStep(setupBody!.Base32Secret, DateTimeOffset.UtcNow);

        var confirmRes = await client.PostAsJsonAsync("/api/v1/auth/mfa/confirm", new MfaConfirmRequest(totpCode));
        confirmRes.StatusCode.Should().Be(HttpStatusCode.OK);
        string oldCookieHeader = confirmRes.Headers.GetValues("Set-Cookie").First();
        var confirmBody = await confirmRes.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", confirmBody!.AccessToken);

        // 5. /auth/me & /admin/audit/verify succeed for SYSTEM_ADMIN
        var meRes = await client.GetAsync("/api/v1/auth/me");
        meRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var me = await meRes.Content.ReadFromJsonAsync<CurrentUserDto>();
        me!.MfaEnabled.Should().BeTrue();
        me.MustChangePassword.Should().BeFalse();

        var verifyRes = await client.GetAsync("/api/v1/admin/audit/verify");
        verifyRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var integrity = await verifyRes.Content.ReadFromJsonAsync<AuditIntegrityResult>();
        integrity!.IsValid.Should().BeTrue();

        // 6. Refresh without CSRF header must fail with 403
        var noCsrfRefresh = await client.PostAsync("/api/v1/auth/refresh", null);
        noCsrfRefresh.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 7. Refresh WITH CSRF header succeeds and rotates token
        using var refreshReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        refreshReq.Headers.Add("X-Requested-With", "HammerBudget");
        var refreshRes = await client.SendAsync(refreshReq);
        refreshRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 8. Reuse detection: replaying the old rotated refresh token must return 401 and write TOKEN_REUSE_DETECTED
        using var replayClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var replayReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        replayReq.Headers.Add("X-Requested-With", "HammerBudget");
        replayReq.Headers.Add("Cookie", oldCookieHeader.Split(';')[0]);
        var replayRes = await replayClient.SendAsync(replayReq);
        replayRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            bool reuseLogged = await db.AuditEvents.AnyAsync(a => a.Action == "TOKEN_REUSE_DETECTED");
            reuseLogged.Should().BeTrue();
        }
    }

    [Fact]
    public async Task Lockout_EnumerationParity_And_EntraNoAutoProvisioning_ShouldHold()
    {
        using var client = _factory.CreateClient();

        // Seed a local finance user and an Entra user
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            DateTimeOffset now = DateTimeOffset.UtcNow;

            db.Users.Add(new User
            {
                Id = Guid.NewGuid(),
                FullName = "Benin Finance",
                Email = "finance.bj@hammer.example",
                NormalizedEmail = "FINANCE.BJ@HAMMER.EXAMPLE",
                Role = UserRole.COUNTRY_FINANCE,
                CountryCode = "BJ",
                Status = UserStatus.ACTIVE,
                AuthProvider = AuthProvider.LOCAL,
                PasswordHash = hasher.HashPassword("Finance_Strong_P@ss_2026!"),
                CreatedBy = "TEST",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            });

            db.Users.Add(new User
            {
                Id = Guid.NewGuid(),
                FullName = "Entra Benin Manager",
                Email = "entra.bj@hammer.example",
                NormalizedEmail = "ENTRA.BJ@HAMMER.EXAMPLE",
                Role = UserRole.COUNTRY_MANAGER,
                CountryCode = "BJ",
                Status = UserStatus.ACTIVE,
                AuthProvider = AuthProvider.ENTRA,
                CreatedBy = "TEST",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            });

            await db.SaveChangesAsync();
        }

        // User enumeration parity: unknown user vs wrong password return identical status & detail
        var unknownRes = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("nobody@hammer.example", "WrongPass123!"));
        var wrongRes = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("finance.bj@hammer.example", "WrongPass123!"));
        unknownRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        wrongRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await unknownRes.Content.ReadAsStringAsync()).Should().Contain("Invalid email or password.");
        (await wrongRes.Content.ReadAsStringAsync()).Should().Contain("Invalid email or password.");

        // Trigger 5-attempt lockout (1st already done above, do 4 more)
        for (int i = 0; i < 4; i++)
        {
            await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("finance.bj@hammer.example", "WrongPass123!"));
        }

        // Correct password must now fail while locked out
        var lockedRes = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("finance.bj@hammer.example", "Finance_Strong_P@ss_2026!"));
        lockedRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Entra SSO: pre-provisioned user succeeds; unknown Entra user gets 403
        _factory.EntraClient.ValidCodes["good-code"] = new EntraIdentity("oid-bj-1", "entra.bj@hammer.example", "Entra Benin Manager");
        _factory.EntraClient.ValidCodes["unknown-code"] = new EntraIdentity("oid-stranger", "stranger@external.example", "Stranger");

        var entraOk = await client.PostAsJsonAsync("/api/v1/auth/entra/callback", new EntraCallbackRequest("good-code", "verifier-1234567890"));
        entraOk.StatusCode.Should().Be(HttpStatusCode.OK);
        var entraBody = await entraOk.Content.ReadFromJsonAsync<LoginResponse>();

        // Verify COUNTRY_MANAGER cannot access /api/v1/admin/audit/verify (403)
        using var managerClient = _factory.CreateClient();
        managerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", entraBody!.AccessToken);
        var forbiddenRes = await managerClient.GetAsync("/api/v1/admin/audit/verify");
        forbiddenRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var entraDenied = await client.PostAsJsonAsync("/api/v1/auth/entra/callback", new EntraCallbackRequest("unknown-code", "verifier-1234567890"));
        entraDenied.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
