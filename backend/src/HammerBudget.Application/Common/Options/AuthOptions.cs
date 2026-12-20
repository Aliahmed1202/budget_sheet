namespace HammerBudget.Application.Common.Options;

public class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Issuer { get; set; } = "https://hammer-budget.local";
    public string Audience { get; set; } = "hammer-budget-api";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenIdleMinutes { get; set; } = 30;
    public int SessionAbsoluteHours { get; set; } = 12;
    public string SigningPrivateKeyPem { get; set; } = string.Empty;
    public string SigningKeyId { get; set; } = "hb-key-v1";
}

public class AuthSecurityOptions
{
    public const string SectionName = "AuthSecurity";
    public string PasswordPepper { get; set; } = string.Empty;
    public bool EnableHibpCheck { get; set; }
    public int MaxFailedLoginAttempts { get; set; } = 5;
    public int BaseLockoutMinutes { get; set; } = 15;
    public bool RequireHttpsCookie { get; set; } = true;
    public string CsrfHeaderName { get; set; } = "X-Requested-With";
    public string CsrfHeaderValue { get; set; } = "HammerBudget";
    public bool EnableDevQuickLogin { get; set; }
}

public class EncryptionOptions
{
    public const string SectionName = "Encryption";
    public string MasterKeyBase64 { get; set; } = string.Empty;
}

public class EntraOidcOptions
{
    public const string SectionName = "Entra";
    public string TenantId { get; set; } = string.Empty;
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string RedirectUri { get; set; } = string.Empty;
    public string Authority { get; set; } = "https://login.microsoftonline.com";
}

public class SmtpOptions
{
    public const string SectionName = "Smtp";
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 2525;
    public bool UseTls { get; set; }
    public string FromAddress { get; set; } = "noreply@hammer-budget.local";
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
