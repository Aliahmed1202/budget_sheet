using System.Net.Http.Headers;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using HammerBudget.Infrastructure.Persistence.Seeding;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HammerBudget.IntegrationTests;

[CollectionDefinition("SqlServerIntegration", DisableParallelization = true)]
public sealed class SqlServerIntegrationCollection : ICollectionFixture<SqlServerWebApplicationFactory>;

public sealed class InMemoryEmailSender : IEmailSender
{
    public List<(string To, string Subject, string Body)> SentMessages { get; } = [];

    public Task SendAsync(string toEmail, string subject, string textBody, CancellationToken cancellationToken = default)
    {
        SentMessages.Add((toEmail, subject, textBody));
        return Task.CompletedTask;
    }
}

public sealed class FakeEntraOidcClient : IEntraOidcClient
{
    public Dictionary<string, EntraIdentity> ValidCodes { get; } = new(StringComparer.Ordinal);

    public string BuildAuthorizeUrl(string state, string codeChallenge) =>
        $"https://login.microsoftonline.com/test/oauth2/v2.0/authorize?state={state}&code_challenge={codeChallenge}";

    public Task<EntraIdentity?> ExchangeCodeAsync(string code, string codeVerifier, CancellationToken cancellationToken = default) =>
        Task.FromResult(ValidCodes.TryGetValue(code, out var identity) ? identity : null);
}

public class SqlServerWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public string TestConnectionString { get; } =
        Environment.GetEnvironmentVariable("DB_TEST_CONNECTION_STRING")
        ?? "Server=localhost;Database=HammerBudgetDb_Test;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;";

    public InMemoryEmailSender EmailSender { get; } = new();
    public FakeEntraOidcClient EntraClient { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", TestConnectionString);
        builder.UseSetting("Database:AutoMigrateAndSeed", "false");
        builder.UseSetting("AuthSecurity:RequireHttpsCookie", "false");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(EmailSender);

            services.RemoveAll<IEntraOidcClient>();
            services.AddSingleton<IEntraOidcClient>(EntraClient);
        });
    }

    public async Task InitializeAsync()
    {
        using IServiceScope scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
        var seeder = scope.ServiceProvider.GetRequiredService<ReferenceDataSeeder>();
        await seeder.SeedAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
    }

    public async Task<HttpClient> CreateAuthenticatedClientAsync(UserRole role, string? countryCode = null)
    {
        using IServiceScope scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var tokenService = scope.ServiceProvider.GetRequiredService<ITokenService>();

        bool isScoped = role is UserRole.COUNTRY_MANAGER or UserRole.COUNTRY_FINANCE or UserRole.COUNTRY_HR;
        string? cc = isScoped
            ? (string.IsNullOrWhiteSpace(countryCode) ? "BJ" : countryCode.Trim().ToUpperInvariant())
            : null;

        User? user = await db.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u =>
                u.Role == role &&
                u.CountryCode == cc &&
                u.Status == UserStatus.ACTIVE);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (user is null)
        {
            string email = $"test.{role.ToString().ToLowerInvariant()}.{(cc ?? "global").ToLowerInvariant()}@hammer.example";
            user = new User
            {
                Id = Guid.NewGuid(),
                FullName = $"Test {role} {(cc ?? "Global")}",
                Email = email,
                NormalizedEmail = email.ToUpperInvariant(),
                Role = role,
                CountryCode = cc,
                Status = UserStatus.ACTIVE,
                AuthProvider = AuthProvider.LOCAL,
                PasswordHash = hasher.HashPassword("Test_Pass_2026!#"),
                MfaEnabled = false,
                MfaEnforced = false,
                MustChangePassword = false,
                CreatedBy = "TEST_FACTORY",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            db.Users.Add(user);
        }

        var session = new UserSession
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            RefreshTokenHash = Guid.NewGuid().ToString("N"),
            TokenFamilyId = Guid.NewGuid(),
            IssuedAtUtc = now,
            ExpiresAtUtc = now.AddHours(2),
            LastActivityAtUtc = now
        };
        db.UserSessions.Add(session);
        await db.SaveChangesAsync();

        (string accessToken, _) = tokenService.CreateAccessToken(user, session.Id);
        HttpClient client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }
}
