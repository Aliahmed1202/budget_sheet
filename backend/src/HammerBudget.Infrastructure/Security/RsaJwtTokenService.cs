using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Common.Options;
using HammerBudget.Domain.Entities;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace HammerBudget.Infrastructure.Security;

public sealed class RsaJwtTokenService : ITokenService, IDisposable
{
    private readonly JwtOptions _options;
    private readonly RSA _rsa;
    private readonly RsaSecurityKey _signingKey;

    public RsaJwtTokenService(IOptions<JwtOptions> options, IHostEnvironment? env = null)
    {
        _options = options.Value;
        _rsa = RSA.Create(2048);

        if (!string.IsNullOrWhiteSpace(_options.SigningPrivateKeyPem))
        {
            _rsa.ImportFromPem(_options.SigningPrivateKeyPem);
        }
        else if (env is not null && env.IsProduction())
        {
            throw new InvalidOperationException("Jwt:SigningPrivateKeyPem must be configured in Production.");
        }

        _signingKey = new RsaSecurityKey(_rsa)
        {
            KeyId = _options.SigningKeyId
        };
    }

    public (string Token, DateTimeOffset ExpiresAtUtc) CreateAccessToken(User user, Guid sessionId)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        DateTimeOffset expires = now.AddMinutes(_options.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new("name", user.FullName),
            new(ClaimTypes.Role, user.Role.ToString()),
            new("role", user.Role.ToString()),
            new("sid", sessionId.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };

        if (!string.IsNullOrWhiteSpace(user.CountryCode))
        {
            claims.Add(new Claim("country", user.CountryCode));
        }

        var credentials = new SigningCredentials(_signingKey, SecurityAlgorithms.RsaSha256);
        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expires.UtcDateTime,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    public (string Token, DateTimeOffset ExpiresAtUtc) CreateMfaChallengeToken(User user)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        DateTimeOffset expires = now.AddMinutes(5);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new("purpose", "mfa_challenge"),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };

        var credentials = new SigningCredentials(_signingKey, SecurityAlgorithms.RsaSha256);
        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: $"{_options.Audience}:mfa",
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expires.UtcDateTime,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    public Guid? ValidateMfaChallengeToken(string challengeToken)
    {
        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var parameters = GetValidationParameters();
        parameters.ValidAudience = $"{_options.Audience}:mfa";

        try
        {
            ClaimsPrincipal principal = handler.ValidateToken(challengeToken, parameters, out _);
            string? purpose = principal.FindFirst("purpose")?.Value;
            string? sub = principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (purpose != "mfa_challenge" || !Guid.TryParse(sub, out Guid userId))
            {
                return null;
            }

            return userId;
        }
        catch
        {
            return null;
        }
    }

    public string GenerateOpaqueRefreshToken()
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(48);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public string HashToken(string rawToken)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public TokenValidationParameters GetValidationParameters() =>
        new()
        {
            ValidateIssuer = true,
            ValidIssuer = _options.Issuer,
            ValidateAudience = true,
            ValidAudience = _options.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            ValidateIssuerSigningKey = true,
            RequireSignedTokens = true,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            IssuerSigningKey = new RsaSecurityKey(_rsa.ExportParameters(false)) { KeyId = _options.SigningKeyId }
        };

    public void Dispose() => _rsa.Dispose();
}
