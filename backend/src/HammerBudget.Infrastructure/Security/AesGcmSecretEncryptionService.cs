using System.Security.Cryptography;
using System.Text;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Common.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace HammerBudget.Infrastructure.Security;

public sealed class AesGcmSecretEncryptionService : ISecretEncryptionService
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly byte[] _key;

    public AesGcmSecretEncryptionService(IOptions<EncryptionOptions> options, IHostEnvironment? env = null)
    {
        string rawKey = options.Value.MasterKeyBase64;
        if (string.IsNullOrWhiteSpace(rawKey))
        {
            if (env is not null && env.IsProduction())
            {
                throw new InvalidOperationException("Encryption:MasterKeyBase64 must be configured in Production.");
            }

            // Ephemeral / deterministic dev-only key derivation when no key is configured in dev/tests
            _key = SHA256.HashData(Encoding.UTF8.GetBytes("HammerBudget-DevOnly-Ephemeral-Encryption-Key"));
        }
        else
        {
            byte[] decoded = Convert.FromBase64String(rawKey);
            if (decoded.Length != 32)
            {
                throw new InvalidOperationException("Encryption:MasterKeyBase64 must decode to exactly 32 bytes (256 bits).");
            }
            _key = decoded;
        }
    }

    public string Encrypt(string plaintext)
    {
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
        byte[] plainBytes = Encoding.UTF8.GetBytes(plaintext);
        byte[] cipherBytes = new byte[plainBytes.Length];
        byte[] tag = new byte[TagSize];

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plainBytes, cipherBytes, tag);

        return $"v1:{Convert.ToBase64String(nonce)}:{Convert.ToBase64String(tag)}:{Convert.ToBase64String(cipherBytes)}";
    }

    public string Decrypt(string ciphertext)
    {
        string[] parts = ciphertext.Split(':', 4);
        if (parts.Length != 4 || parts[0] != "v1")
        {
            throw new CryptographicException("Invalid encrypted secret format.");
        }

        byte[] nonce = Convert.FromBase64String(parts[1]);
        byte[] tag = Convert.FromBase64String(parts[2]);
        byte[] cipherBytes = Convert.FromBase64String(parts[3]);
        byte[] plainBytes = new byte[cipherBytes.Length];

        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(nonce, cipherBytes, tag, plainBytes);

        return Encoding.UTF8.GetString(plainBytes);
    }
}
