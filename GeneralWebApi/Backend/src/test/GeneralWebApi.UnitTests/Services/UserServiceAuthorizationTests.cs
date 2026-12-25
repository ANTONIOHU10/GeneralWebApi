using System.Text;
using FluentAssertions;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Users;
using GeneralWebApi.Integration.Repository;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.Integration.Repository.BasesRepository;
using Microsoft.Extensions.Logging;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public sealed class UserServiceAuthorizationTests
{
    private const int ManagerId = 2;
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IRedisCacheService> _cache = new();
    private readonly UserService _sut;

    public UserServiceAuthorizationTests()
    {
        _users.Setup(r => r.GetUserWithEmployeeAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserWithEmployeeDto());
        _users.Setup(r => r.RegisterUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User u, CancellationToken _) => u);
        _sut = new UserService(_users.Object, Mock.Of<IEmployeeRepository>(), _cache.Object, Mock.Of<ILogger<UserService>>());
    }

    private User Existing(int id, string role)
    {
        var user = new User { Id = id, Name = "u", Email = "old@example.com", Role = role };
        _users.Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        return user;
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Manager")]
    public async Task Create_NonAdmin_CannotAssignPrivilegedRole(string role)
    {
        await _sut.Invoking(s => s.CreateAsync(new CreateUserRequest { Password = "x", Role = role }, callerIsAdmin: false))
            .Should().ThrowAsync<UnauthorizedAccessException>();
        _users.Verify(r => r.RegisterUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("User", false)]
    [InlineData("Admin", true)]
    public async Task Create_AllowedRole_Succeeds(string role, bool isAdmin)
    {
        await _sut.CreateAsync(new CreateUserRequest { Password = "x", Role = role }, isAdmin);
        _users.Verify(r => r.RegisterUserAsync(It.Is<User>(u => u.Role == role), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(ManagerId, "Manager", "Admin", null)]          // promote self
    [InlineData(5, "User", "Admin", null)]                     // promote another user
    [InlineData(1, "Admin", null, "attacker@example.com")]     // take over an admin through password reset
    [InlineData(3, "Manager", null, "attacker@example.com")]
    public async Task Update_Manager_CannotEscalate(int targetId, string currentRole, string? newRole, string? newEmail)
    {
        var target = Existing(targetId, currentRole);

        await _sut.Invoking(s => s.UpdateAsync(targetId, new UpdateUserRequest { Role = newRole, Email = newEmail }, ManagerId, false))
            .Should().ThrowAsync<UnauthorizedAccessException>();

        target.Role.Should().Be(currentRole);
        target.Email.Should().Be("old@example.com");
        _users.Verify(r => r.UpdateAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(5, "User")]
    [InlineData(ManagerId, "Manager")]
    public async Task Update_Manager_CanEditUsersAndSelf_WithUnchangedRole(int targetId, string role)
    {
        var target = Existing(targetId, role);
        await _sut.UpdateAsync(targetId, new UpdateUserRequest { Role = role, Email = "new@example.com" }, ManagerId, false);
        target.Email.Should().Be("new@example.com");
    }

    [Fact]
    public async Task Update_Admin_CanChangeRoles()
    {
        var target = Existing(5, "User");
        await _sut.UpdateAsync(5, new UpdateUserRequest { Role = "Manager" }, 1, true);
        target.Role.Should().Be("Manager");
    }

    [Fact]
    public async Task ExportUsers_DoesNotContainPasswordHash()
    {
        _users.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new User { Id = 1, Name = "alice", PasswordHash = "SECRET-HASH" }]);
        var export = new CSVExportService(Mock.Of<ILogger<CSVExportService>>(), _users.Object,
            Mock.Of<IProductRepository>(), Mock.Of<IFileDocumentRepository>());

        var csv = Encoding.UTF8.GetString(await export.ExportUsersToCSVAsync());

        csv.Should().Contain("alice").And.NotContain("PasswordHash").And.NotContain("SECRET-HASH");
    }

    [Fact]
    public async Task Update_ChangingRoleAndName_ClearsTheCachedClaimsOfTheOldName()
    {
        Existing(5, "Manager").Name = "Alice";

        await _sut.UpdateAsync(5, new UpdateUserRequest { Username = "alicia", Role = "User" }, callerUserId: 1, callerIsAdmin: true);

        _cache.Verify(c => c.RemoveAsync("user_info:alice"), Times.Once);
    }
}
