using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Infrastructure.Persistence;
using HammerBudget.Infrastructure.Persistence.Seeding;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HammerBudget.IntegrationTests;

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
}
