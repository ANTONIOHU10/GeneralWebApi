using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Users;
using GeneralWebApi.Identity.Services;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using GeneralWebApi.Logging.Services;
using GeneralWebApi.Messaging.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using AccountService = GeneralWebApi.Identity.Services.UserService;
using UserAdministration = GeneralWebApi.Application.Services.UserService;

namespace GeneralWebApi.IntegrationTests;

/// <summary>
/// An account and its employee are created together or not at all. The names that are too long
/// for one of the two tables stand for any error of the database between the two rows.
/// </summary>
[Collection("Testcontainers")]
public sealed class UserCreationTestContainerTests
{
    private readonly DbContextOptions<ApplicationDbContext> _options;
    private readonly string _key = Guid.NewGuid().ToString("N")[..8];
    private string Email => $"{_key}@example.com";

    public UserCreationTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(dbFixture.ConnectionString, o => o.EnableRetryOnFailure()).Options;
    }

    [Fact]
    public async Task Register_CreatesAccountLinkedToItsEmployee()
    {
        (await RegisterAsync(_key)).Success.Should().BeTrue();
        await ShouldBeLinkedAsync();
    }

    [Fact]
    public async Task Register_WhenEmployeeCannotBeSaved_LeavesNoAccount_AndTellsNoDetails()
    {
        var (success, message) = await RegisterAsync(_key.PadRight(60, 'x')); // An account allows 100, a first name 50

        success.Should().BeFalse();
        message.Should().NotContainAny("entity", "truncated", "Employees", "inner exception");
        await ShouldBeAbsentAsync();
        (await RegisterAsync(_key)).Success.Should().BeTrue("the email address must still be free");
    }

    [Fact]
    public async Task Create_CreatesAccountLinkedToItsEmployee()
    {
        await using var db = new ApplicationDbContext(_options);
        var created = await Administration(db).CreateAsync(NewUser(_key), callerIsAdmin: true);

        created.EmployeeName.Should().Be("Anna Neri");
        await ShouldBeLinkedAsync();
    }

    [Fact]
    public async Task Create_WhenAccountCannotBeSaved_LeavesNoEmployee()
    {
        await using var db = new ApplicationDbContext(_options);
        await Administration(db).Invoking(s => s.CreateAsync(NewUser(_key.PadRight(101, 'x')), callerIsAdmin: true))
            .Should().ThrowAsync<DbUpdateException>();
        await ShouldBeAbsentAsync();
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public async Task Update_AddsEmployeeTogetherWithTheAccount(int phoneLength, bool saved)
    {
        await using var db = new ApplicationDbContext(_options);
        var user = new User { Name = _key, Email = Email, Role = "User", PasswordHash = "x", CreatedBy = "Test" };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var update = () => Administration(db).UpdateAsync(user.Id,
            new UpdateUserRequest { FirstName = "Anna", LastName = "Neri", PhoneNumber = new string('1', phoneLength) }, 1, true);

        if (saved)
        {
            await update.Should().NotThrowAsync();
            await ShouldBeLinkedAsync();
            return;
        }
        await update.Should().ThrowAsync<DbUpdateException>();
        await using var after = new ApplicationDbContext(_options);
        (await after.Employees.AnyAsync(e => e.Email == Email)).Should().BeFalse();
    }

    private CreateUserRequest NewUser(string name) =>
        new() { Username = name, Email = Email, Password = "Test@123", FirstName = "Anna", LastName = "Neri" };

    private async Task<(bool Success, string ErrorMessage)> RegisterAsync(string name)
    {
        await using var db = new ApplicationDbContext(_options);
        return await new AccountService(Mock.Of<IJwtService>(), Mock.Of<ILoggingService>(), Users(db), Employees(db),
            Mock.Of<IRedisCacheService>(), Mock.Of<IRefreshTokenRepository>(), Mock.Of<IPasswordResetTokenRepository>(),
            Mock.Of<IEmailMessagePublisher>(), Mock.Of<IEmailDeduplicator>(), Mock.Of<ITwoFactorService>()).RegisterUserAsync(name, "Test@123", Email);
    }

    private static UserAdministration Administration(ApplicationDbContext db) =>
        new(Users(db), Employees(db), Mock.Of<IRedisCacheService>(), NullLogger<UserAdministration>.Instance);

    private static UserRepository Users(ApplicationDbContext db) => new(db, NullLogger<UserRepository>.Instance);

    private static EmployeeRepository Employees(ApplicationDbContext db) => new(db, NullLogger<EmployeeRepository>.Instance);

    private async Task ShouldBeLinkedAsync()
    {
        await using var db = new ApplicationDbContext(_options);
        var user = await db.Users.Include(u => u.Employee).SingleAsync(u => u.Email == Email);
        user.Employee.Should().NotBeNull();
        user.Employee!.Email.Should().Be(Email);
        user.Employee.IsActive.Should().BeTrue();
        user.Employee.Version.Should().Be(1);
        user.Employee.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(5));
        user.Employee.UpdatedAt.Should().NotBeNull();
        (await db.Employees.CountAsync(e => e.Email == Email)).Should().Be(1);
    }

    private async Task ShouldBeAbsentAsync()
    {
        await using var db = new ApplicationDbContext(_options);
        (await db.Users.AnyAsync(u => u.Email == Email)).Should().BeFalse();
        (await db.Employees.AnyAsync(e => e.Email == Email)).Should().BeFalse();
    }
}
