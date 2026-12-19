using System.Security.Cryptography;
using FluentAssertions;
using HammerBudget.Application.Common.Options;
using HammerBudget.Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace HammerBudget.UnitTests.Security;

public class TotpAndEncryptionTests
{
    [Fact]
    public void TotpService_ShouldGenerateValidateAndRejectInvalidCodes()
    {
        var totp = new TotpService();
        string secret = totp.GenerateSecret();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string code = TotpService.ComputeTotpForStep(secret, now);

        totp.ValidateCode(secret, code, now).Should().BeTrue();
        totp.ValidateCode(secret, "000000", now.AddMinutes(10)).Should().BeFalse();
        totp.BuildOtpAuthUri("HammerGroup", "user@hammer.example", secret).Should().StartWith("otpauth://totp/");
        totp.GenerateRecoveryCodes(10).Should().HaveCount(10);
    }

    [Fact]
    public void AesGcmSecretEncryptionService_ShouldEncryptDecryptAndDetectTampering()
    {
        string keyBase64 = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var svc = new AesGcmSecretEncryptionService(Options.Create(new EncryptionOptions { MasterKeyBase64 = keyBase64 }));

        string cipher = svc.Encrypt("JBSWY3DPEHPK3PXP");
        svc.Decrypt(cipher).Should().Be("JBSWY3DPEHPK3PXP");

        string tampered = cipher[..^2] + (cipher[^2..] == "AA" ? "BB" : "AA");
        Action act = () => svc.Decrypt(tampered);
        act.Should().Throw<CryptographicException>();
    }
}
