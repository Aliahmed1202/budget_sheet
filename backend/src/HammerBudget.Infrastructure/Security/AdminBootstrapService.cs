using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.Infrastructure.Security;

public sealed class AdminBootstrapService
{
    private readonly IAppDbContext _dbContext;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IPasswordPolicyValidator _passwordPolicy;
    private readonly IAuditService _audit;

    public AdminBootstrapService(
        IAppDbContext dbContext,
        IPasswordHasher passwordHasher,
        IPasswordPolicyValidator passwordPolicy,
        IAuditService audit)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
        _passwordPolicy = passwordPolicy;
        _audit = audit;
    }

    public async Task<(bool Succeeded, string Message)> BootstrapAsync(
        string email,
        string fullName,
        string password,
        CancellationToken cancellationToken = default)
    {
        bool adminExists = await _dbContext.Users
            .IgnoreQueryFilters()
            .AnyAsync(u => u.Role == UserRole.SYSTEM_ADMIN && u.Status != UserStatus.DEACTIVATED, cancellationToken);

        if (adminExists)
        {
            return (false, "Bootstrap disabled: an active System Admin already exists.");
        }

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(password))
        {
            return (false, "BOOTSTRAP_ADMIN_EMAIL, BOOTSTRAP_ADMIN_FULLNAME, and BOOTSTRAP_ADMIN_PASSWORD must be provided.");
        }

        var (isValid, errors) = await _passwordPolicy.ValidateAsync(password, null, cancellationToken);
        if (!isValid)
        {
            return (false, $"Bootstrap password rejected: {string.Join(" ", errors)}");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        string hash = _passwordHasher.HashPassword(password);
        var admin = new User
        {
            Id = Guid.NewGuid(),
            FullName = fullName.Trim(),
            Email = email.Trim(),
            NormalizedEmail = email.Trim().ToUpperInvariant(),
            Role = UserRole.SYSTEM_ADMIN,
            CountryCode = null,
            Status = UserStatus.ACTIVE,
            AuthProvider = AuthProvider.LOCAL,
            PasswordHash = hash,
            MfaEnabled = false,
            MfaEnforced = true,
            MustChangePassword = true,
            CreatedBy = "BOOTSTRAP_CLI",
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            Source = DataSourceChannel.MANUAL,
            SourceRef = "BOOTSTRAP_CLI",
            ImportedBy = "BOOTSTRAP_CLI",
            ImportedAtUtc = now
        };

        _dbContext.Users.Add(admin);
        _dbContext.UserPasswordHistories.Add(new UserPasswordHistory
        {
            Id = Guid.NewGuid(),
            UserId = admin.Id,
            PasswordHash = hash,
            CreatedAtUtc = now
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            "User",
            admin.Id.ToString(),
            "ADMIN_BOOTSTRAPPED",
            "Initial System Admin created via one-time bootstrap CLI.",
            ActorIdOverride: admin.Id,
            ActorNameOverride: "BOOTSTRAP_CLI",
            ActorRoleOverride: "SYSTEM"), cancellationToken);

        return (true, $"System Admin '{admin.Email}' created. Password change and MFA enrollment are required on first login.");
    }
}
