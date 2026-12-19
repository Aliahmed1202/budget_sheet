using FluentAssertions;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using HammerBudget.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.UnitTests.Security;

public class AuditAndCountryFilterTests
{
    private sealed class StubCurrentUser : ICurrentUserService
    {
        public Guid? UserId { get; init; }
        public string? Email { get; init; }
        public string? FullName { get; init; }
        public UserRole? Role { get; init; }
        public string? CountryCode { get; init; }
        public Guid? SessionId { get; init; }
        public bool IsAuthenticated { get; init; }
        public bool IsGlobalScope => Role is UserRole.HIGH_BOARD or UserRole.SYSTEM_ADMIN;
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "UnitTest";
        public string? CorrelationId => "corr-1";
    }

    [Fact]
    public async Task AuditService_ShouldMaintainHashChain_AndDetectTampering()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var db = new AppDbContext(options);

        var audit = new AuditService(db);
        await audit.WriteAsync(new AuditWriteRequest("User", "1", "CREATE", "Created user 1"));
        await audit.WriteAsync(new AuditWriteRequest("User", "2", "CREATE", "Created user 2"));

        var valid = await audit.VerifyIntegrityAsync();
        valid.IsValid.Should().BeTrue();
        valid.TotalEventsChecked.Should().Be(2);

        // Tamper with first event
        var first = await db.AuditEvents.OrderBy(a => a.SequenceNumber).FirstAsync();
        first.Details = "Tampered details";
        await db.SaveChangesAsync();

        var invalid = await audit.VerifyIntegrityAsync();
        invalid.IsValid.Should().BeFalse();
        invalid.FirstInvalidSequenceNumber.Should().Be(first.SequenceNumber);
    }

    [Fact]
    public async Task AppDbContext_ShouldIsolateCountryScopedQueries_AndAllowGlobalRoles()
    {
        string dbName = Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        await using (var seedDb = new AppDbContext(options))
        {
            seedDb.Countries.AddRange(
                new Country { CountryCode = "BJ", Name = "Benin", CurrencyCode = "XOF" },
                new Country { CountryCode = "SN", Name = "Senegal", CurrencyCode = "XOF" });

            seedDb.Projects.AddRange(
                new Project { Id = Guid.NewGuid(), Code = "BJ-1", CountryCode = "BJ", Customer = "MTN", Name = "Benin P1", Sector = "TE", QbCostCenter = "CC1" },
                new Project { Id = Guid.NewGuid(), Code = "SN-1", CountryCode = "SN", Customer = "Orange", Name = "Senegal P1", Sector = "TE", QbCostCenter = "CC2" });

            await seedDb.SaveChangesAsync();
        }

        var beninManager = new StubCurrentUser
        {
            IsAuthenticated = true,
            UserId = Guid.NewGuid(),
            Role = UserRole.COUNTRY_MANAGER,
            CountryCode = "BJ"
        };

        await using (var bjDb = new AppDbContext(options, beninManager))
        {
            var projects = await bjDb.Projects.ToListAsync();
            projects.Should().ContainSingle(p => p.CountryCode == "BJ");
        }

        var highBoard = new StubCurrentUser
        {
            IsAuthenticated = true,
            UserId = Guid.NewGuid(),
            Role = UserRole.HIGH_BOARD
        };

        await using (var hbDb = new AppDbContext(options, highBoard))
        {
            var projects = await hbDb.Projects.ToListAsync();
            projects.Should().HaveCount(2);
        }
    }
}
