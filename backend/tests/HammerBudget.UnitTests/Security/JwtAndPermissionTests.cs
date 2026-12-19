using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using FluentAssertions;
using HammerBudget.Application.Common.Options;
using HammerBudget.Application.Security;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Security;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace HammerBudget.UnitTests.Security;

public class JwtAndPermissionTests
{
    [Fact]
    public void RsaJwtTokenService_ShouldValidateIssuedToken_AndRejectTamperedOrAlgNoneTokens()
    {
        using var rsa = RSA.Create(2048);
        string pem = rsa.ExportPkcs8PrivateKeyPem();

        using var tokenSvc = new RsaJwtTokenService(Options.Create(new JwtOptions
        {
            Issuer = "https://hammer.test",
            Audience = "hammer-api",
            AccessTokenMinutes = 15,
            SigningPrivateKeyPem = pem,
            SigningKeyId = "test-kid"
        }));

        var user = new User
        {
            Id = Guid.NewGuid(),
            FullName = "Benin Manager",
            Email = "manager.bj@hammer.example",
            Role = UserRole.COUNTRY_MANAGER,
            CountryCode = "BJ"
        };

        (string jwt, _) = tokenSvc.CreateAccessToken(user, Guid.NewGuid());
        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = handler.ValidateToken(jwt, tokenSvc.GetValidationParameters(), out var validated);
        validated.Should().NotBeNull();
        principal.FindFirst("country")?.Value.Should().Be("BJ");

        // Reject alg=none unsigned token
        string[] parts = jwt.Split('.');
        string unsignedHeader = Base64UrlEncoder.Encode("""{"alg":"none","typ":"JWT"}""");
        string algNoneJwt = $"{unsignedHeader}.{parts[1]}.";

        Action act = () => handler.ValidateToken(algNoneJwt, tokenSvc.GetValidationParameters(), out _);
        act.Should().Throw<SecurityTokenException>();
    }

    [Fact]
    public void RolePermissionMap_ShouldEnforceSpecCapabilityBoundaries()
    {
        RolePermissionMap.HasPermission(UserRole.HIGH_BOARD, Permissions.ForecastApprove).Should().BeTrue();
        RolePermissionMap.HasPermission(UserRole.HIGH_BOARD, Permissions.ForecastWrite).Should().BeFalse();

        RolePermissionMap.HasPermission(UserRole.COUNTRY_MANAGER, Permissions.UsersManageCountry).Should().BeTrue();
        RolePermissionMap.HasPermission(UserRole.COUNTRY_MANAGER, Permissions.UsersManageAll).Should().BeFalse();

        RolePermissionMap.HasPermission(UserRole.COUNTRY_FINANCE, Permissions.CloseWrite).Should().BeTrue();
        RolePermissionMap.HasPermission(UserRole.COUNTRY_FINANCE, Permissions.UsersManageCountry).Should().BeFalse();

        RolePermissionMap.HasPermission(UserRole.COUNTRY_HR, Permissions.HrStaffWrite).Should().BeTrue();
        RolePermissionMap.HasPermission(UserRole.COUNTRY_HR, Permissions.ForecastRead).Should().BeFalse();

        RolePermissionMap.HasPermission(UserRole.SYSTEM_ADMIN, Permissions.AuditVerify).Should().BeTrue();
        RolePermissionMap.HasPermission(UserRole.SYSTEM_ADMIN, Permissions.ForecastApprove).Should().BeFalse();
    }
}
