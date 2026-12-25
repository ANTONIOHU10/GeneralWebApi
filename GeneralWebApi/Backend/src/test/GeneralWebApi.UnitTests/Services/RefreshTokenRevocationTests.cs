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

        var users = new Mock<IUserRepository>();
        users.Setup(r => r.GetByNameAsync("alice", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = 1, Name = "alice", Role = "User" });

        var jwt = new Mock<IJwtService>();
        jwt.Setup(j => j.GenerateAccessToken(It.IsAny<IEnumerable<Claim>>())).Returns("access");
        jwt.Setup(j => j.GenerateRefreshToken()).Returns("new");

        _sut = new UserService(jwt.Object, Mock.Of<ILoggingService>(), users.Object, Mock.Of<IEmployeeRepository>(),
            cache.Object, _tokens.Object, Mock.Of<IPasswordResetTokenRepository>(), Mock.Of<IEmailMessagePublisher>());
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
}
