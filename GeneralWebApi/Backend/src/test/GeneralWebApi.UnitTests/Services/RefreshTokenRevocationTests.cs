using System.Security.Claims;
using FluentAssertions;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Identity.Services;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Logging.Services;
using GeneralWebApi.Messaging.Services;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public sealed class RefreshTokenRevocationTests
{
    private readonly Mock<IRefreshTokenRepository> _tokens = new();
    private readonly UserService _sut;

    public RefreshTokenRevocationTests()
    {
        // Redis is up and still remembers the token
        var cache = new Mock<IRedisCacheService>();
        cache.Setup(c => c.IsCacheAvailable()).Returns(true);
        cache.Setup(c => c.GetAsync<string>("refreshToken:old")).ReturnsAsync("alice");

        var user = new User { Id = 1, Name = "alice", Email = "a@example.com", Role = "User" };
        var users = new Mock<IUserRepository>();
        users.Setup(r => r.GetByNameAsync("alice", It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        users.Setup(r => r.ValidateUserAsync("alice", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        var jwt = new Mock<IJwtService>();
        jwt.Setup(j => j.GenerateAccessToken(It.IsAny<IEnumerable<Claim>>())).Returns("access");
        jwt.Setup(j => j.GenerateRefreshToken()).Returns("new");

        _sut = new UserService(jwt.Object, Mock.Of<ILoggingService>(), users.Object, Mock.Of<IEmployeeRepository>(),
            cache.Object, _tokens.Object, Mock.Of<IPasswordResetTokenRepository>(), Mock.Of<IEmailMessagePublisher>(),
            Mock.Of<IEmailDeduplicator>(), Mock.Of<ITwoFactorService>());
        user.PasswordHash = _sut.GeneratePasswordHash("Old@12345");
    }

    [Fact]
    public async Task RevokedToken_IsRefused_EvenIfStillCached()
    {
        // GetByTokenAsync does not return revoked tokens
        _tokens.Setup(r => r.GetByTokenAsync("old")).ReturnsAsync((RefreshToken?)null);
        (await _sut.RefreshTokenAsync("old")).Success.Should().BeFalse();
    }

    [Fact]
    public async Task ActiveToken_IsRotated()
    {
        _tokens.Setup(r => r.GetByTokenAsync("old")).ReturnsAsync(
            new RefreshToken { Token = "old", UserId = 1, Username = "alice", ExpiresAt = DateTime.UtcNow.AddDays(1) });

        var result = await _sut.RefreshTokenAsync("old");

        result.Success.Should().BeTrue();
        result.RefreshToken.Should().Be("new");
        _tokens.Verify(r => r.RevokeTokenAsync("old"), Times.Once);
        _tokens.Verify(r => r.AddAsync(It.Is<RefreshToken>(t => t.Token == "new")), Times.Once);
    }

    [Fact]
    public async Task UpdatePassword_SignsOutOtherSessionsOnly()
    {
        var result = await _sut.UpdatePasswordAsync("alice", "Old@12345", "New@67890", "current");

        result.Success.Should().BeTrue();
        _tokens.Verify(r => r.RevokeUserTokensAsync(1, "current"), Times.Once);
    }

    [Fact]
    public async Task UpdatePassword_WrongOldPassword_KeepsSessions()
    {
        var result = await _sut.UpdatePasswordAsync("alice", "wrong", "New@67890", "current");

        result.Success.Should().BeFalse();
        _tokens.Verify(r => r.RevokeUserTokensAsync(It.IsAny<int>(), It.IsAny<string?>()), Times.Never);
    }
}
