using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using FluentAssertions;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Identity.Helpers;
using GeneralWebApi.Identity.Services;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using GeneralWebApi.Logging.Services;
using GeneralWebApi.Messaging.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public sealed class TwoFactorTestContainerTests
{
    private const string Password = "Right@12345";

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 5, 4, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly DbContextOptions<ApplicationDbContext> _options;
    private readonly TestClock _clock = new();
    private readonly TwoFactorProtector _protector = new("test secret");
    private readonly string _name = $"tf-{Guid.NewGuid():N}";

    public TwoFactorTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(dbFixture.ConnectionString, o => o.EnableRetryOnFailure()).Options;
    }

    [Fact]
    public async Task Login_AsksForTheCode_OnlyAfterTheSetupIsConfirmed()
    {
        var user = await AddUserAsync();
        (await LoginAsync(Password)).Status.Should().Be(LoginStatus.Success);
        var otherSession = (await LoginAsync(Password)).RefreshToken!;
        var ownSession = (await LoginAsync(Password)).RefreshToken!;

        var setup = await TwoFactorAsync(s => s.StartSetupAsync(user, _name));
        setup.QrCode.Should().StartWith("data:image/png;base64,");
        (await LoginAsync(Password)).Status.Should().Be(LoginStatus.Success, "a setup that was given up must not lock anyone out");
        (await TwoFactorAsync(s => s.EnableAsync(user, "000000", ownSession))).Should().BeNull();

        var secret = await SecretAsync(user);
        setup.Secret.Should().Be(Totp.ToBase32(secret));
        (await TwoFactorAsync(s => s.EnableAsync(user, Code(secret), ownSession))).Should().HaveCount(10).And.OnlyHaveUniqueItems();
        (await IsActiveAsync(ownSession)).Should().BeTrue();
        (await IsActiveAsync(otherSession)).Should().BeFalse("it was opened without a code");
        await FluentActions.Awaiting(() => TwoFactorAsync(s => s.StartSetupAsync(user, _name))).Should().ThrowAsync<InvalidOperationException>();

        (await LoginAsync("Wrong@12345")).Should().Be(new LoginResult(LoginStatus.Failed));
        var first = await LoginAsync(Password);
        first.Status.Should().Be(LoginStatus.TwoFactorRequired);
        (first.AccessToken, first.RefreshToken).Should().Be((null, null));

        (await EnterAsync(first, Code(secret))).Status.Should().Be(LoginStatus.WrongCode, "the setup has used this code");
        _clock.Now += TimeSpan.FromSeconds(60);
        var code = Code(secret);
        var second = await EnterAsync(first, $" {code[..3]} {code[3..]}");
        second.Status.Should().Be(LoginStatus.Success);
        (second.Username, second.RememberMe).Should().Be((_name, true));
        (await IsActiveAsync(second.RefreshToken!)).Should().BeTrue();
        (await EnterAsync(first, code)).Status.Should().Be(LoginStatus.WrongCode, "a code works once");
    }

    [Fact]
    public async Task FirstStep_ExpiresAndCannotBeForged()
    {
        var (user, secret, _) = await AddProtectedUserAsync();
        var first = await LoginAsync(Password);

        _clock.Now += TimeSpan.FromMinutes(5);
        (await EnterAsync(first, Code(secret))).Status.Should().Be(LoginStatus.Failed);
        (await EnterAsync(first with { TwoFactorToken = "forged" }, Code(secret))).Status.Should().Be(LoginStatus.Failed);

        var next = await LoginAsync(Password);
        await using var db = new ApplicationDbContext(_options);
        await db.Users.Where(u => u.Id == user).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsDeleted, true));
        (await EnterAsync(next, Code(secret))).Status.Should().Be(LoginStatus.Failed);
    }

    [Fact]
    public async Task FiveWrongCodes_LockTheUser_AlsoWhenSentTogether()
    {
        var (user, secret, recovery) = await AddProtectedUserAsync();
        var wrong = Code(secret) == "123456" ? "654321" : "123456";

        var outcomes = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => TwoFactorAsync(s => s.VerifyAsync(user, wrong))));
        outcomes.Count(o => o == TwoFactorOutcome.WrongCode).Should().BeLessThan(5);
        outcomes.Should().NotContain(TwoFactorOutcome.Accepted);

        (await TwoFactorAsync(s => s.VerifyAsync(user, Code(secret)))).Should().Be(TwoFactorOutcome.Locked);
        (await TwoFactorAsync(s => s.VerifyAsync(user, recovery[0]))).Should().Be(TwoFactorOutcome.Locked);

        _clock.Now += TimeSpan.FromMinutes(15);
        for (var i = 0; i < 4; i++)
            (await TwoFactorAsync(s => s.VerifyAsync(user, wrong))).Should().Be(TwoFactorOutcome.WrongCode);
        (await TwoFactorAsync(s => s.VerifyAsync(user, Code(secret)))).Should().Be(TwoFactorOutcome.Accepted);
        (await TwoFactorAsync(s => s.VerifyAsync(user, wrong))).Should().Be(TwoFactorOutcome.WrongCode, "the count starts again");
    }

    [Fact]
    public async Task Codes_WorkOnce_AlsoWhenSentTogether()
    {
        var (user, secret, recovery) = await AddProtectedUserAsync();

        foreach (var code in new[] { Code(secret), recovery[3].ToLowerInvariant() })
        {
            var outcomes = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => TwoFactorAsync(s => s.VerifyAsync(user, code))));
            outcomes.Count(o => o == TwoFactorOutcome.Accepted).Should().Be(1);
            _clock.Now += TimeSpan.FromMinutes(20);
        }
        (await TwoFactorAsync(s => s.GetStatusAsync(user))).RecoveryCodesLeft.Should().Be(9);

        var (outcome, renewed) = await TwoFactorAsync(s => s.RenewRecoveryCodesAsync(user, Code(secret)));
        outcome.Should().Be(TwoFactorOutcome.Accepted);
        (await TwoFactorAsync(s => s.VerifyAsync(user, recovery[0]))).Should().Be(TwoFactorOutcome.WrongCode);
        (await TwoFactorAsync(s => s.VerifyAsync(user, renewed[0]))).Should().Be(TwoFactorOutcome.Accepted);

        await using var db = new ApplicationDbContext(_options);
        var row = await db.UserTwoFactors.SingleAsync(t => t.UserId == user);
        row.Secret.Should().NotContain(Totp.ToBase32(secret));
        row.RecoveryCodes.Should().NotContainAny(renewed);
    }

    [Fact]
    public async Task TurnedOff_ByTheUserWithACode_OrByAnAdmin()
    {
        var (user, secret, _) = await AddProtectedUserAsync();
        (await TwoFactorAsync(s => s.DisableAsync(user, "000000"))).Should().Be(TwoFactorOutcome.WrongCode);
        (await TwoFactorAsync(s => s.DisableAsync(user, Code(secret)))).Should().Be(TwoFactorOutcome.Accepted);
        var session = (await LoginAsync(Password)).RefreshToken!;
        (await TwoFactorAsync(s => s.ResetAsync(user))).Should().BeFalse("there is nothing to reset");
        (await IsActiveAsync(session)).Should().BeTrue();

        await EnableAsync(user);
        var first = await LoginAsync(Password);
        (await TwoFactorAsync(s => s.ResetAsync(user))).Should().BeTrue();
        (await IsActiveAsync(session)).Should().BeFalse();
        (await EnterAsync(first, "000000")).Status.Should().Be(LoginStatus.Failed);
        (await LoginAsync(Password)).Status.Should().Be(LoginStatus.Success);
    }

    [Fact]
    public async Task WhoHasLeft_CannotSignInOrRenewTheSession()
    {
        var user = await AddUserAsync();
        await SetLastDayAsync(user, null);
        var session = (await LoginAsync(Password)).RefreshToken!;

        await SetLastDayAsync(user, DateTime.Today);
        (await LoginAsync(Password)).Status.Should().Be(LoginStatus.Success, "the last day is a day of work");
        session = (await RefreshAsync(session)).RefreshToken!;

        await SetLastDayAsync(user, DateTime.Today.AddDays(-1));
        (await LoginAsync(Password)).Status.Should().Be(LoginStatus.Failed);
        (await RefreshAsync(session)).Success.Should().BeFalse();

        await SetLastDayAsync(user, null);
        (await RefreshAsync(session)).Success.Should().BeTrue("the date was a mistake");
        var (secret, _) = await EnableAsync(user);
        var first = await LoginAsync(Password);
        first.Status.Should().Be(LoginStatus.TwoFactorRequired);

        await SetLastDayAsync(user, DateTime.Today.AddDays(-1));
        (await EnterAsync(first, Code(secret))).Status.Should().Be(LoginStatus.Failed);
        (await LoginAsync(Password)).Status.Should().Be(LoginStatus.Failed, "no code is asked for");
    }

    private async Task SetLastDayAsync(int userId, DateTime? lastDay)
    {
        await using var db = new ApplicationDbContext(_options);
        var user = await db.Users.Include(u => u.Employee).SingleAsync(u => u.Id == userId);
        user.Employee ??= new Employee
        {
            FirstName = "Anna", LastName = "Leaver", EmployeeNumber = _name[..20], TaxCode = _name[..16],
            Email = $"{_name}@example.com", HireDate = DateTime.Today.AddYears(-1), EmploymentStatus = "Active"
        };
        user.Employee.TerminationDate = lastDay;
        await db.SaveChangesAsync();
    }

    private async Task<(bool Success, string? AccessToken, string? RefreshToken)> RefreshAsync(string refreshToken)
    {
        await using var db = new ApplicationDbContext(_options);
        return await Users(db).RefreshTokenAsync(refreshToken);
    }

    private string Code(byte[] secret) => Totp.CodeAt(secret, Totp.StepAt(_clock.Now));

    private async Task<int> AddUserAsync()
    {
        await using var db = new ApplicationDbContext(_options);
        var user = new User { Name = _name, Email = "x", Role = "User", PasswordHash = Users(db).GeneratePasswordHash(Password) };
        db.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    private async Task<(int User, byte[] Secret, string[] Recovery)> AddProtectedUserAsync()
    {
        var user = await AddUserAsync();
        var (secret, recovery) = await EnableAsync(user);
        return (user, secret, recovery);
    }

    private async Task<(byte[] Secret, string[] Recovery)> EnableAsync(int user)
    {
        await TwoFactorAsync(s => s.StartSetupAsync(user, _name));
        var secret = await SecretAsync(user);
        var recovery = await TwoFactorAsync(s => s.EnableAsync(user, Code(secret), null));
        _clock.Now += TimeSpan.FromSeconds(60); // The code is used up
        return (secret, recovery!);
    }

    private async Task<byte[]> SecretAsync(int user)
    {
        await using var db = new ApplicationDbContext(_options);
        return _protector.Decrypt((await db.UserTwoFactors.SingleAsync(t => t.UserId == user)).Secret, $"secret:{user}")!;
    }

    private async Task<bool> IsActiveAsync(string refreshToken)
    {
        await using var db = new ApplicationDbContext(_options);
        return !(await db.RefreshTokens.SingleAsync(t => t.Token == refreshToken)).IsRevoked;
    }

    private async Task<T> TwoFactorAsync<T>(Func<TwoFactorService, Task<T>> action)
    {
        await using var db = new ApplicationDbContext(_options);
        return await action(TwoFactor(db));
    }

    private async Task<LoginResult> LoginAsync(string password)
    {
        await using var db = new ApplicationDbContext(_options);
        return await Users(db).LoginAsync(_name, password, rememberMe: true);
    }

    private async Task<LoginResult> EnterAsync(LoginResult first, string code)
    {
        await using var db = new ApplicationDbContext(_options);
        return await Users(db).CompleteTwoFactorLoginAsync(first.TwoFactorToken!, code);
    }

    private TwoFactorService TwoFactor(ApplicationDbContext db) =>
        new(new UserTwoFactorRepository(db), new RefreshTokenRepository(db), _protector,
            new ConfigurationBuilder().Build(), Mock.Of<ILoggingService>(), _clock);

    private UserService Users(ApplicationDbContext db)
    {
        var jwt = new Mock<IJwtService>();
        jwt.Setup(j => j.GenerateAccessToken(It.IsAny<IEnumerable<Claim>>())).Returns("access");
        jwt.Setup(j => j.GenerateRefreshToken()).Returns(() => Guid.NewGuid().ToString());
        return new UserService(jwt.Object, Mock.Of<ILoggingService>(), new UserRepository(db, NullLogger<UserRepository>.Instance),
            Mock.Of<IEmployeeRepository>(), Mock.Of<IRedisCacheService>(), new RefreshTokenRepository(db),
            Mock.Of<IPasswordResetTokenRepository>(), Mock.Of<IEmailMessagePublisher>(), Mock.Of<IEmailDeduplicator>(), TwoFactor(db));
    }
}
