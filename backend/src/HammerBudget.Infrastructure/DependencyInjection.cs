using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Common.Options;
using HammerBudget.Application.Ingestion;
using HammerBudget.Infrastructure.Analytics;
using HammerBudget.Infrastructure.ChangeRequests;
using HammerBudget.Infrastructure.Forecasts;
using HammerBudget.Infrastructure.Hr;
using HammerBudget.Infrastructure.MonthlyClose;
using HammerBudget.Infrastructure.ProjectTax;
using HammerBudget.Infrastructure.Ingestion;
using HammerBudget.Infrastructure.Persistence;
using HammerBudget.Infrastructure.Persistence.Seeding;
using HammerBudget.Infrastructure.Security;
using HammerBudget.Infrastructure.Users;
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
        services.AddScoped<Benin2026DataSeeder>();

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
        services.AddScoped<IUserManagementService, UserManagementService>();
        services.AddScoped<AdminBootstrapService>();

        // Triple-Channel Ingestion & Connector Framework
        services.AddSingleton<IExcelTemplateService, ExcelTemplateService>();
        services.AddSingleton<IQuickBooksClient, SimulatedQuickBooksClient>();
        services.AddSingleton<IErpClient, SimulatedErpClient>();
        services.AddSingleton<IDataConnector, GenericRestCsvConnector>();
        services.AddScoped<IIngestionPipeline, IngestionPipeline>();
        services.AddScoped<IConnectorService, ConnectorService>();
        services.AddScoped<IForecastService, ForecastService>();
        services.AddScoped<IHrStaffService, HrStaffService>();
        services.AddScoped<IChangeRequestService, ChangeRequestService>();
        services.AddScoped<IMonthlyCloseService, MonthlyCloseService>();
        services.AddScoped<IAnalyticsService, AnalyticsService>();
        services.AddScoped<IProjectTaxOverrideService, ProjectTaxOverrideService>();

        return services;
    }
}
