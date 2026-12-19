using FluentAssertions;
using HammerBudget.Application.Common.Options;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using HammerBudget.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HammerBudget.UnitTests.Security;

public class PasswordSecurityTests
{
    [Fact]
    public void Argon2PasswordHasher_ShouldHashVerifyAndRespectPepper()
    {
        var hasher = new Argon2PasswordHasher(Options.Create(new AuthSecurityOptions { PasswordPepper = "pepper-v1" }));
        string hash = hasher.HashPassword("StrongP@ssword2026!");

        hash.Should().StartWith("$argon2id$");
        hasher.VerifyPassword("StrongP@ssword2026!", hash).Should().BeTrue();
        hasher.VerifyPassword("WrongP@ssword2026!", hash).Should().BeFalse();

        var differentPepperHasher = new Argon2PasswordHasher(Options.Create(new AuthSecurityOptions { PasswordPepper = "pepper-v2" }));
        differentPepperHasher.VerifyPassword("StrongP@ssword2026!", hash).Should().BeFalse();
    }

    [Fact]
    public async Task PasswordPolicyValidator_ShouldEnforceLengthComplexityCommonListAndHistory()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var db = new AppDbContext(options);

        var hasher = new Argon2PasswordHasher(Options.Create(new AuthSecurityOptions()));
        var validator = new PasswordPolicyValidator(db, hasher, Options.Create(new AuthSecurityOptions()));

        var (shortOk, shortErrors) = await validator.ValidateAsync("Abc1!short", null);
        shortOk.Should().BeFalse();
        shortErrors.Should().Contain(e => e.Contains("12 characters"));

        var (commonOk, _) = await validator.ValidateAsync("password1234", null);
        commonOk.Should().BeFalse();

        Guid userId = Guid.NewGuid();
        db.Users.Add(new User
        {
            Id = userId,
            FullName = "Test User",
            Email = "test@hammer.example",
            NormalizedEmail = "TEST@HAMMER.EXAMPLE",
            Role = UserRole.COUNTRY_FINANCE,
            CountryCode = "BJ",
            Status = UserStatus.ACTIVE,
            CreatedBy = "TEST",
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        });

        string oldPass = "Unique_Strong_Pass_#1";
        db.UserPasswordHistories.Add(new UserPasswordHistory
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            PasswordHash = hasher.HashPassword(oldPass),
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        var (reuseOk, reuseErrors) = await validator.ValidateAsync(oldPass, userId);
        reuseOk.Should().BeFalse();
        reuseErrors.Should().Contain(e => e.Contains("last 5 passwords"));

        var (goodOk, goodErrors) = await validator.ValidateAsync("BrandNew_Strong_Pass_#2", userId);
        goodOk.Should().BeTrue();
        goodErrors.Should().BeEmpty();
    }
}
