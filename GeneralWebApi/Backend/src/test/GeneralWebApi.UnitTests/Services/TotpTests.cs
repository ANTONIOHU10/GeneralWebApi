using System.Text;
using FluentAssertions;
using GeneralWebApi.Identity.Helpers;
using GeneralWebApi.Identity.Services;

namespace GeneralWebApi.UnitTests.Services;

public sealed class TotpTests
{
    private static readonly byte[] Secret = Encoding.ASCII.GetBytes("12345678901234567890");

    [Theory] // The last 6 of the 8 digits in RFC 6238, appendix B
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(1111111111, "050471")]
    [InlineData(1234567890, "005924")]
    [InlineData(2000000000, "279037")]
    [InlineData(20000000000, "353130")]
    public void Code_IsTheOneOfTheStandard(long seconds, string code) =>
        Totp.CodeAt(Secret, seconds / Totp.StepSeconds).Should().Be(code);

    [Theory]
    [InlineData(-2, false)]
    [InlineData(-1, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Clock_MayDifferByOneStep(int steps, bool accepted)
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1234567890);
        var step = Totp.StepAt(now) + steps;
        Totp.FindStep(Secret, Totp.CodeAt(Secret, step), now).Should().Be(accepted ? step : null);
    }

    [Theory]
    [InlineData("f", "MY")]
    [InlineData("foobar", "MZXW6YTBOI")]
    [InlineData("12345678901234567890", "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ")]
    public void Base32_IsTheOneOfTheStandard(string text, string expected) =>
        Totp.ToBase32(Encoding.ASCII.GetBytes(text)).Should().Be(expected);

    [Fact]
    public void Encrypted_IsReadOnlyWithTheSameKeyAndPurpose()
    {
        var protector = new TwoFactorProtector("one secret");
        var text = protector.Encrypt(Secret, "secret:1");

        protector.Decrypt(text, "secret:1").Should().Equal(Secret);
        protector.Decrypt(text, "secret:2").Should().BeNull();
        new TwoFactorProtector("another secret").Decrypt(text, "secret:1").Should().BeNull();
        protector.Decrypt((text[0] == 'A' ? "B" : "A") + text[1..], "secret:1").Should().BeNull();
        protector.Decrypt("AAAA", "secret:1").Should().BeNull();
        protector.Decrypt("not base64!", "secret:1").Should().BeNull();
    }
}
