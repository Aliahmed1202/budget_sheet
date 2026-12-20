using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using HammerBudget.Api.Middleware;
using HammerBudget.Api.Security;
using HammerBudget.Application;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Infrastructure;
using HammerBudget.Infrastructure.Persistence;
using HammerBudget.Infrastructure.Persistence.Seeding;
using HammerBudget.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
});

builder.Host.UseSerilog((context, services, configuration) =>
{
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console(new CompactJsonFormatter());
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, HttpCurrentUserService>();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<ITokenService>((options, tokenService) =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = tokenService.GetValidationParameters();
    });

builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddAuthorization();

string[] allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:3000"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("StrictSpaCors", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowCredentials()
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
            .WithHeaders("Authorization", "Content-Type", "X-Requested-With", "X-Correlation-Id", "If-Match");
    });
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", httpContext =>
    {
        string ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"auth:{ip}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        string key = httpContext.User.Identity?.Name
            ?? httpContext.Connection.RemoteIpAddress?.ToString()
            ?? "anonymous";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: key,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 300,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
});

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "Hammer Group Enterprise Budgeting API",
        Version = "v1"
    });
});

var app = builder.Build();

// Support one-shot CLI seed: dotnet run -- --seed-reference
if (args.Contains("--seed-reference", StringComparer.OrdinalIgnoreCase))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    var seeder = scope.ServiceProvider.GetRequiredService<ReferenceDataSeeder>();
    int count = await seeder.SeedAsync();
    Log.Information("Reference seed completed. Inserted {Count} records.", count);
    return;
}

// Support one-shot CLI Benin 2026 seed: dotnet run -- --seed-benin
if (args.Contains("--seed-benin", StringComparer.OrdinalIgnoreCase))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    var refSeeder = scope.ServiceProvider.GetRequiredService<ReferenceDataSeeder>();
    await refSeeder.SeedAsync();
    var beninSeeder = scope.ServiceProvider.GetRequiredService<Benin2026DataSeeder>();
    bool seeded = await beninSeeder.SeedAsync();
    Log.Information("Benin 2026 seed completed. NewlySeeded={Seeded}", seeded);
    return;
}

// Support one-shot CLI bootstrap: dotnet run -- --bootstrap-admin
if (args.Contains("--bootstrap-admin", StringComparer.OrdinalIgnoreCase))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    var bootstrap = scope.ServiceProvider.GetRequiredService<AdminBootstrapService>();
    string email = Environment.GetEnvironmentVariable("BOOTSTRAP_ADMIN_EMAIL") ?? string.Empty;
    string fullName = Environment.GetEnvironmentVariable("BOOTSTRAP_ADMIN_FULLNAME") ?? "System Administrator";
    string password = Environment.GetEnvironmentVariable("BOOTSTRAP_ADMIN_PASSWORD") ?? string.Empty;
    var (ok, msg) = await bootstrap.BootstrapAsync(email, fullName, password);
    if (!ok)
    {
        Log.Error("Bootstrap failed: {Message}", msg);
        Environment.ExitCode = 1;
        return;
    }
    Log.Information("{Message}", msg);
    return;
}

if (app.Configuration.GetValue<bool>("Database:AutoMigrateAndSeed"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    var seeder = scope.ServiceProvider.GetRequiredService<ReferenceDataSeeder>();
    await seeder.SeedAsync();
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHsts();
}

app.UseCors("StrictSpaCors");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health/live", () => Results.Ok(new { status = "Live", timestampUtc = DateTimeOffset.UtcNow }));

app.MapGet("/health/ready", async (AppDbContext dbContext, CancellationToken cancellationToken) =>
{
    bool canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
    return canConnect
        ? Results.Ok(new { status = "Ready", database = "Connected" })
        : Results.Problem("Database unavailable", statusCode: StatusCodes.Status503ServiceUnavailable);
});

app.MapControllers();

app.Run();

public partial class Program;
