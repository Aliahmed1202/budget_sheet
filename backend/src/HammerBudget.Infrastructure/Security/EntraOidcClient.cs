using System.IdentityModel.Tokens.Jwt;
using System.Text.Json;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Common.Options;
using Microsoft.Extensions.Options;

namespace HammerBudget.Infrastructure.Security;

public sealed class EntraOidcClient : IEntraOidcClient
{
    private readonly EntraOidcOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;

    public EntraOidcClient(IOptions<EntraOidcOptions> options, IHttpClientFactory httpClientFactory)
    {
        _options = options.Value;
        _httpClientFactory = httpClientFactory;
    }

    public string BuildAuthorizeUrl(string state, string codeChallenge)
    {
        if (string.IsNullOrWhiteSpace(_options.TenantId) || string.IsNullOrWhiteSpace(_options.ClientId))
        {
            throw new InvalidOperationException("Entra ID OIDC is not configured.");
        }

        string baseUrl = $"{_options.Authority.TrimEnd('/')}/{Uri.EscapeDataString(_options.TenantId)}/oauth2/v2.0/authorize";
        var query = new Dictionary<string, string>
        {
            ["client_id"] = _options.ClientId,
            ["response_type"] = "code",
            ["redirect_uri"] = _options.RedirectUri,
            ["response_mode"] = "query",
            ["scope"] = "openid profile email",
            ["state"] = state,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256"
        };

        string qs = string.Join("&", query.Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));
        return $"{baseUrl}?{qs}";
    }

    public async Task<EntraIdentity?> ExchangeCodeAsync(string code, string codeVerifier, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.TenantId) || string.IsNullOrWhiteSpace(_options.ClientId))
        {
            return null;
        }

        string tokenEndpoint = $"{_options.Authority.TrimEnd('/')}/{Uri.EscapeDataString(_options.TenantId)}/oauth2/v2.0/token";
        HttpClient client = _httpClientFactory.CreateClient("entra");

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = _options.ClientId,
            ["client_secret"] = _options.ClientSecret,
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = _options.RedirectUri,
            ["code_verifier"] = codeVerifier
        });

        using HttpResponseMessage response = await client.PostAsync(tokenEndpoint, form, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        if (!doc.RootElement.TryGetProperty("id_token", out JsonElement idTokenEl))
        {
            return null;
        }

        string? idToken = idTokenEl.GetString();
        if (string.IsNullOrWhiteSpace(idToken))
        {
            return null;
        }

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(idToken);
        string? oid = jwt.Claims.FirstOrDefault(c => c.Type == "oid" || c.Type == "sub")?.Value;
        string? email = jwt.Claims.FirstOrDefault(c => c.Type == "email" || c.Type == "preferred_username" || c.Type == "upn")?.Value;
        string? name = jwt.Claims.FirstOrDefault(c => c.Type == "name")?.Value ?? email;

        if (string.IsNullOrWhiteSpace(oid) || string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        return new EntraIdentity(oid, email, name ?? email);
    }
}
