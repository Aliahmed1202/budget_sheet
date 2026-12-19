using System.Security.Cryptography;
using System.Text;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Common.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HammerBudget.Infrastructure.Security;

public sealed class PasswordPolicyValidator : IPasswordPolicyValidator
{
    private static readonly HashSet<string> CommonBreachedPasswords = new(StringComparer.OrdinalIgnoreCase)
    {
        "password1234", "123456789012", "qwerty123456", "admin1234567", "welcome12345",
        "hammergroup1", "letmein12345", "changeme1234", "password2026", "p@ssword1234",
        "abc123456789", "football1234", "iloveyou1234", "superman1234", "trustno12345"
    };

    private readonly IAppDbContext _dbContext;
    private readonly IPasswordHasher _passwordHasher;
    private readonly AuthSecurityOptions _options;
    private readonly IHttpClientFactory? _httpClientFactory;

    public PasswordPolicyValidator(
        IAppDbContext dbContext,
        IPasswordHasher passwordHasher,
        IOptions<AuthSecurityOptions> options,
        IHttpClientFactory? httpClientFactory = null)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
        _options = options.Value;
        _httpClientFactory = httpClientFactory;
    }

    public async Task<(bool IsValid, IReadOnlyList<string> Errors)> ValidateAsync(
        string password,
        Guid? userId,
        CancellationToken cancellationToken = default)
    {
        var errors = new List<string>();

        if (string.IsNullOrEmpty(password) || password.Length < 12)
        {
            errors.Add("Password must be at least 12 characters long.");
        }

        if (!password.Any(char.IsUpper))
        {
            errors.Add("Password must contain at least one uppercase letter.");
        }

        if (!password.Any(char.IsLower))
        {
            errors.Add("Password must contain at least one lowercase letter.");
        }

        if (!password.Any(char.IsDigit))
        {
            errors.Add("Password must contain at least one digit.");
        }

        if (!password.Any(ch => !char.IsLetterOrDigit(ch)))
        {
            errors.Add("Password must contain at least one special character.");
        }

        if (CommonBreachedPasswords.Contains(password))
        {
            errors.Add("Password is too common and cannot be used.");
        }

        if (errors.Count == 0 && _options.EnableHibpCheck && _httpClientFactory is not null)
        {
            bool breached = await IsHibpBreachedAsync(password, cancellationToken);
            if (breached)
            {
                errors.Add("Password has appeared in a known data breach and cannot be used.");
            }
        }

        if (errors.Count == 0 && userId.HasValue)
        {
            var lastFiveHashes = await _dbContext.UserPasswordHistories
                .AsNoTracking()
                .Where(h => h.UserId == userId.Value)
                .OrderByDescending(h => h.CreatedAtUtc)
                .Take(5)
                .Select(h => h.PasswordHash)
                .ToListAsync(cancellationToken);

            foreach (string oldHash in lastFiveHashes)
            {
                if (_passwordHasher.VerifyPassword(password, oldHash))
                {
                    errors.Add("Password cannot reuse any of your last 5 passwords.");
                    break;
                }
            }
        }

        return (errors.Count == 0, errors);
    }

    private async Task<bool> IsHibpBreachedAsync(string password, CancellationToken cancellationToken)
    {
        try
        {
            string sha1 = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(password)));
            string prefix = sha1[..5];
            string suffix = sha1[5..];

            HttpClient client = _httpClientFactory!.CreateClient("hibp");
            string response = await client.GetStringAsync($"https://api.pwnedpasswords.com/range/{prefix}", cancellationToken);
            foreach (string line in response.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.StartsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        catch
        {
            // Fail open on external HIBP network timeout so login/reset is not DoS'd.
        }

        return false;
    }
}
