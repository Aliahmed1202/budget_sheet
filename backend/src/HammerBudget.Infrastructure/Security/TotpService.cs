using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using HammerBudget.Application.Common.Interfaces;

namespace HammerBudget.Infrastructure.Security;

public sealed class TotpService : ITotpService
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int StepSeconds = 30;
    private const int Digits = 6;

    public string GenerateSecret()
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(20);
        return ToBase32(bytes);
    }

    public string BuildOtpAuthUri(string issuer, string email, string base32Secret)
    {
        string escapedIssuer = Uri.EscapeDataString(issuer);
        string escapedAccount = Uri.EscapeDataString(email);
        return $"otpauth://totp/{escapedIssuer}:{escapedAccount}?secret={base32Secret}&issuer={escapedIssuer}&algorithm=SHA1&digits={Digits}&period={StepSeconds}";
    }

    public bool ValidateCode(string base32Secret, string code, DateTimeOffset? utcNow = null)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        string normalizedCode = code.Trim().Replace(" ", string.Empty, StringComparison.Ordinal);
        if (normalizedCode.Length != Digits || !normalizedCode.All(char.IsDigit))
        {
            return false;
        }

        byte[] key = FromBase32(base32Secret);
        long currentStep = (utcNow ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds() / StepSeconds;

        for (long offset = -1; offset <= 1; offset++)
        {
            string expected = ComputeTotp(key, currentStep + offset);
            if (CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(normalizedCode),
                Encoding.ASCII.GetBytes(expected)))
            {
                return true;
            }
        }

        return false;
    }

    public IReadOnlyList<string> GenerateRecoveryCodes(int count = 10)
    {
        var codes = new List<string>(count);
        for (int i = 0; i < count; i++)
        {
            byte[] bytes = RandomNumberGenerator.GetBytes(5);
            string hex = Convert.ToHexString(bytes);
            codes.Add($"{hex[..5]}-{hex[5..]}");
        }
        return codes;
    }

    public static string ComputeTotpForStep(string base32Secret, DateTimeOffset timestampUtc)
    {
        byte[] key = FromBase32(base32Secret);
        long step = timestampUtc.ToUnixTimeSeconds() / StepSeconds;
        return ComputeTotp(key, step);
    }

    private static string ComputeTotp(byte[] key, long timestep)
    {
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, timestep);

        Span<byte> hash = stackalloc byte[20];
        HMACSHA1.HashData(key, counter, hash);

        int offset = hash[^1] & 0x0F;
        int binary = ((hash[offset] & 0x7F) << 24)
                   | ((hash[offset + 1] & 0xFF) << 16)
                   | ((hash[offset + 2] & 0xFF) << 8)
                   | (hash[offset + 3] & 0xFF);

        int otp = binary % 1_000_000;
        return otp.ToString("D6");
    }

    private static string ToBase32(byte[] data)
    {
        var sb = new StringBuilder((data.Length * 8 + 4) / 5);
        int buffer = 0;
        int bitsLeft = 0;

        foreach (byte b in data)
        {
            buffer = (buffer << 8) | b;
            bitsLeft += 8;
            while (bitsLeft >= 5)
            {
                bitsLeft -= 5;
                sb.Append(Base32Alphabet[(buffer >> bitsLeft) & 0x1F]);
            }
        }

        if (bitsLeft > 0)
        {
            sb.Append(Base32Alphabet[(buffer << (5 - bitsLeft)) & 0x1F]);
        }

        return sb.ToString();
    }

    private static byte[] FromBase32(string base32)
    {
        string clean = base32.Trim().TrimEnd('=').ToUpperInvariant();
        var output = new List<byte>((clean.Length * 5) / 8);
        int buffer = 0;
        int bitsLeft = 0;

        foreach (char c in clean)
        {
            int val = Base32Alphabet.IndexOf(c);
            if (val < 0)
            {
                throw new FormatException("Invalid Base32 character in TOTP secret.");
            }

            buffer = (buffer << 5) | val;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                bitsLeft -= 8;
                output.Add((byte)((buffer >> bitsLeft) & 0xFF));
            }
        }

        return output.ToArray();
    }
}
