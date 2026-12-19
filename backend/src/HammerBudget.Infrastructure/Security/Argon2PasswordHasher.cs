using System.Security.Cryptography;
using System.Text;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Common.Options;
using Konscious.Security.Cryptography;
using Microsoft.Extensions.Options;

namespace HammerBudget.Infrastructure.Security;

public sealed class Argon2PasswordHasher : IPasswordHasher
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int MemorySizeKb = 65536;
    private const int Iterations = 3;
    private const int Parallelism = 2;

    private readonly string _pepper;
    private readonly string _dummyHash;

    public Argon2PasswordHasher(IOptions<AuthSecurityOptions> options)
    {
        _pepper = options.Value.PasswordPepper ?? string.Empty;
        _dummyHash = HashPassword("Dummy_Constant_Time_Calibration_Password_#2026!");
    }

    public string HashPassword(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = ComputeArgon2id(password, salt, MemorySizeKb, Iterations, Parallelism);
        return $"$argon2id$v=19$m={MemorySizeKb},t={Iterations},p={Parallelism}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool VerifyPassword(string password, string encodedHash)
    {
        if (string.IsNullOrWhiteSpace(encodedHash))
        {
            return false;
        }

        string[] parts = encodedHash.Split('$', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 5 || parts[0] != "argon2id")
        {
            return false;
        }

        if (!TryParseParams(parts[2], out int memKb, out int iterations, out int parallelism))
        {
            return false;
        }

        byte[] salt;
        byte[] expectedHash;
        try
        {
            salt = Convert.FromBase64String(parts[3]);
            expectedHash = Convert.FromBase64String(parts[4]);
        }
        catch (FormatException)
        {
            return false;
        }

        byte[] actualHash = ComputeArgon2id(password, salt, memKb, iterations, parallelism);
        return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
    }

    public void VerifyDummy(string password)
    {
        _ = VerifyPassword(password, _dummyHash);
    }

    private byte[] ComputeArgon2id(string password, byte[] salt, int memKb, int iterations, int parallelism)
    {
        byte[] input = Encoding.UTF8.GetBytes(string.IsNullOrEmpty(_pepper) ? password : $"{password}:{_pepper}");
        using var argon2 = new Argon2id(input)
        {
            Salt = salt,
            DegreeOfParallelism = parallelism,
            MemorySize = memKb,
            Iterations = iterations
        };
        return argon2.GetBytes(HashSize);
    }

    private static bool TryParseParams(string paramPart, out int memKb, out int iterations, out int parallelism)
    {
        memKb = 0;
        iterations = 0;
        parallelism = 0;

        foreach (string token in paramPart.Split(','))
        {
            string[] kv = token.Split('=', 2);
            if (kv.Length != 2 || !int.TryParse(kv[1], out int val))
            {
                return false;
            }

            switch (kv[0])
            {
                case "m":
                    memKb = val;
                    break;
                case "t":
                    iterations = val;
                    break;
                case "p":
                    parallelism = val;
                    break;
            }
        }

        return memKb > 0 && iterations > 0 && parallelism > 0;
    }
}
