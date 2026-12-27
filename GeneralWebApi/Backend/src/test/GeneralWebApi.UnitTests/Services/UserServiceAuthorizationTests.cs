using System.Text;
using FluentAssertions;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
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
    private readonly Mock<IEmployeeRepository> _employees = new();
    private readonly Mock<IRedisCacheService> _cache = new();
    private readonly UserService _sut;

    public UserServiceAuthorizationTests()
    {
        _users.Setup(r => r.GetUserWithEmployeeAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserWithEmployeeDto());
        _users.Setup(r => r.RegisterUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User u, CancellationToken _) => u);
        _sut = new UserService(_users.Object, _employees.Object, _cache.Object, Mock.Of<ILogger<UserService>>());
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

    private Employee ExistingEmployee(int id, params int[] linkedUsers)
    {
        var employee = new Employee { Id = id, FirstName = "Mario", LastName = "Rossi", Email = "mario@example.com" };
        _employees.Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(employee);
        _users.Setup(r => r.GetIdsByEmployeeAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync([.. linkedUsers]);
        return employee;
    }

    [Fact]
    public async Task Update_Admin_LinksAnEmployee_WithoutChangingTheirData()
    {
        var user = Existing(5, "User");
        var employee = ExistingEmployee(40);

        await _sut.UpdateAsync(5, new UpdateUserRequest { EmployeeId = 40, Email = "new@example.com", FirstName = "Other" }, 1, true);

        user.EmployeeId.Should().Be(40);
        employee.Email.Should().Be("mario@example.com");
        employee.FirstName.Should().Be("Mario");
        _employees.Verify(r => r.UpdateAsync(It.IsAny<Employee>(), It.IsAny<CancellationToken>()), Times.Never);
        _employees.Verify(r => r.AddAsync(It.IsAny<Employee>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(null, 40)]
    public async Task Update_ZeroRemovesTheLink_AndNullKeepsIt(int? requested, int? expected)
    {
        var user = Existing(5, "User");
        user.EmployeeId = 40;
        ExistingEmployee(40, 5);

        await _sut.UpdateAsync(5, new UpdateUserRequest { EmployeeId = requested }, 1, true);

        user.EmployeeId.Should().Be(expected);
    }

    [Fact]
    public async Task Update_EmployeeOfAnotherAccount_IsRefused()
    {
        var user = Existing(5, "User");
        ExistingEmployee(40, 6);

        await _sut.Invoking(s => s.UpdateAsync(5, new UpdateUserRequest { EmployeeId = 40 }, 1, true))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("*already linked*");

        user.EmployeeId.Should().BeNull();
        _users.Verify(r => r.UpdateAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(40)]
    [InlineData(0)]
    public async Task Update_Manager_CannotChangeTheLink(int requested)
    {
        var user = Existing(ManagerId, "Manager");
        user.EmployeeId = 30;
        ExistingEmployee(40);

        await _sut.Invoking(s => s.UpdateAsync(ManagerId, new UpdateUserRequest { EmployeeId = requested }, ManagerId, false))
            .Should().ThrowAsync<UnauthorizedAccessException>();

        user.EmployeeId.Should().Be(30);
    }

    [Theory]
    [InlineData("old@example.com", "mario@example.com")]
    [InlineData("new@example.com", "new@example.com")]
    public async Task Update_EmployeeEmailFollowsOnlyAChangedAccountEmail(string sent, string expected)
    {
        Existing(5, "User").EmployeeId = 40;
        var employee = ExistingEmployee(40, 5);

        await _sut.UpdateAsync(5, new UpdateUserRequest { Email = sent }, 1, true);

        employee.Email.Should().Be(expected);
    }

    [Fact]
    public async Task Delete_FreesTheEmployeeForAnotherAccount()
    {
        var user = Existing(5, "User");
        user.EmployeeId = 40;

        await _sut.DeleteAsync(5);

        user.EmployeeId.Should().BeNull();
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
