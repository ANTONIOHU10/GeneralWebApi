using FluentAssertions;
using GeneralWebApi.Common.Helpers;

namespace GeneralWebApi.UnitTests.Services;

public class SensitiveJsonTests
{
    [Theory]
    [InlineData("""{"data":{"token":{"accessToken":"eyJ.a.b","refreshToken": "x\"y"}}}""",
        """{"data":{"token":{"accessToken":"***","refreshToken": "***"}}}""")]
    [InlineData("""{"username":"anna","Password":"secret1"}""", """{"username":"anna","Password":"***"}""")]
    [InlineData("""{"PasswordHash":"abc","Email":"a@b.it"}""", """{"PasswordHash":"***","Email":"a@b.it"}""")]
    // Cut off in the middle of the value
    [InlineData("""{"name":"a","newPassword":"sec""", """{"name":"a","newPassword":"***" """)]
    [InlineData("""{"firstName":"Anna","notes":"new password"}""", """{"firstName":"Anna","notes":"new password"}""")]
    [InlineData(null, null)]
    public void Mask_HidesOnlyPasswordsAndTokens(string? json, string? expected) =>
        SensitiveJson.Mask(json).Should().Be(expected?.TrimEnd());
}
