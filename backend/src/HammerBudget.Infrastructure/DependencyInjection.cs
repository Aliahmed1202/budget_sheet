using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Common.Options;
using HammerBudget.Infrastructure.Persistence;
using HammerBudget.Infrastructure.Persistence.Seeding;
using HammerBudget.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HammerBudget.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        string? connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = "Server=localhost;Database=HammerBudgetDb;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;";
        }

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<AuthSecurityOptions>(configuration.GetSection(AuthSecurityOptions.SectionName));
        services.Configure<EncryptionOptions>(configuration.GetSection(EncryptionOptions.SectionName));
        services.Configure<EntraOidcOptions>(configuration.GetSection(EntraOidcOptions.SectionName));
        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));

        services.AddHttpClient();

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(connectionString, sql =>
            {
                sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                sql.EnableRetryOnFailure(maxRetryCount: 3);
            }));

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<ReferenceDataSeeder>();

        // Security & Auth services
        services.AddSingleton<IPasswordHasher, Argon2PasswordHasher>();
        services.AddSingleton<ISecretEncryptionService, AesGcmSecretEncryptionService>();
        services.AddSingleton<ITotpService, TotpService>();
        services.AddSingleton<ITokenService, RsaJwtTokenService>();

        services.AddScoped<IPasswordPolicyValidator, PasswordPolicyValidator>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IEmailSender, SmtpEmailSender>();
        services.AddScoped<IEntraOidcClient, EntraOidcClient>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<AdminBootstrapService>();

        return services;
    }
}
