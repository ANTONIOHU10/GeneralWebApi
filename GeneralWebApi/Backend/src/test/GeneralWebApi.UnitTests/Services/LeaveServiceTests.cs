using FluentAssertions;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.DTOs.Leave;
using GeneralWebApi.DTOs.Notification;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Integration.Repository.LeaveRepository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Task = System.Threading.Tasks.Task;

namespace GeneralWebApi.UnitTests.Services;

/// <summary>
/// Employee 1 is the manager of 2 and 3. The user IDs are 10 times the employee IDs; 90 is an admin without employee.
/// </summary>
public sealed class LeaveServiceTests : IDisposable
{
    private const int Manager = 10, Worker = 20, Colleague = 30, Admin = 90, Unlinked = 91;
    private static readonly DateOnly Monday = new(2027, 3, 1);

    private readonly DbContextOptions<ApplicationDbContext> _options = new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
    private readonly ApplicationDbContext _context;
    private readonly Mock<INotificationService> _notifications = new();
    private readonly LeaveService _sut;

    public LeaveServiceTests()
    {
        _context = new ApplicationDbContext(_options);
        _context.AddRange(CreateEmployee(1), CreateEmployee(2, 1), CreateEmployee(3, 1));
        _context.AddRange(
            CreateUser(Manager, 1), CreateUser(Worker, 2), CreateUser(Colleague, 3),
            CreateUser(Admin, null, "Admin"), CreateUser(Unlinked, null));
        _context.SaveChanges();
        _context.ChangeTracker.Clear();
        _sut = CreateService(_context);
    }

    public void Dispose() => _context.Dispose();

    [Theory]
    [InlineData(1, 1, 1)] // Monday
    [InlineData(1, 5, 5)] // Monday to Friday
    [InlineData(5, 8, 2)] // Friday to Monday
    [InlineData(6, 7, 0)] // weekend
    [InlineData(1, 14, 10)] // two weeks
    public void CountWorkingDays_SkipsWeekends(int start, int end, int expected)
    {
        LeaveRequest.CountWorkingDays(new(2027, 3, start), new(2027, 3, end)).Should().Be(expected);
    }

    [Fact]
    public async Task Create_SavesAPendingRequestAndNotifiesTheManager()
    {
        var created = await RequestAsync(Worker, 0, 7);

        created.Should().BeEquivalentTo(new { EmployeeId = 2, WorkingDays = 6, Status = "Pending", EmployeeName = "F2 L2" });
        VerifyNotified(Manager, "Leave Approval Required: F2 L2");
        _notifications.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Create_WithoutManager_NotifiesTheAdmins()
    {
        await RequestAsync(Manager);
        VerifyNotified(Admin, "Leave Approval Required: F1 L1");
    }

    [Fact]
    public async Task Create_StaysSaved_WhenTheNotificationFails()
    {
        _notifications.Setup(n => n.CreateAsync(It.IsAny<CreateNotificationDto>(), It.IsAny<CancellationToken>())).ThrowsAsync(new Exception());
        await RequestAsync(Worker);
        (await _context.LeaveRequests.CountAsync()).Should().Be(1);
    }

    [Theory]
    [InlineData("Annual", "2027-03-05", "2027-03-01", "*before the start*")]
    [InlineData("Annual", "2027-03-06", "2027-03-07", "*no working day*")]
    [InlineData("Annual", "2027-12-30", "2028-01-03", "*within one year*")]
    [InlineData("Annual", null, null, "*required*")]
    [InlineData("Party", "2027-03-01", "2027-03-01", "*type must be*")]
    public async Task Create_RefusesInvalidValues(string type, string? start, string? end, string message)
    {
        var act = () => _sut.CreateAsync(Worker, new CreateLeaveRequestDto
        {
            Type = type,
            StartDate = start == null ? default : DateOnly.Parse(start),
            EndDate = end == null ? default : DateOnly.Parse(end)
        });
        await act.Should().ThrowAsync<ArgumentException>().WithMessage(message);
    }

    [Fact]
    public async Task Create_NeedsAnEmployee()
    {
        await FluentActions.Awaiting(() => RequestAsync(Unlinked)).Should().ThrowAsync<InvalidOperationException>().WithMessage("*not linked*");
        (await _sut.GetMineAsync(Unlinked)).HasEmployee.Should().BeFalse();
    }

    [Theory]
    [InlineData("Pending", true)]
    [InlineData("Approved", true)]
    [InlineData("Rejected", false)]
    [InlineData("Withdrawn", false)]
    public async Task Create_RefusesDaysThatAreAlreadyTaken(string status, bool refused)
    {
        await SeedAsync(2, status, 0, 2);
        await RequestAsync(Colleague, 2, 3); // somebody else's leave does not matter
        await RequestAsync(Worker, 3, 4); // the day after

        var act = () => RequestAsync(Worker, 2, 2);
        if (refused)
            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*already have leave*");
        else
            await act.Should().NotThrowAsync();
    }

    [Theory]
    [InlineData(Manager, false)]
    [InlineData(Admin, true)]
    public async Task Approve_ByManagerOrAdmin(int userId, bool isAdmin)
    {
        var id = await SeedAsync(2);
        (await _sut.ApproveAsync(id, userId, isAdmin)).Status.Should().Be("Approved");

        _context.ChangeTracker.Clear();
        var saved = await _context.LeaveRequests.SingleAsync();
        saved.Should().BeEquivalentTo(new { Status = "Approved", DecidedBy = userId.ToString(), Version = 2 });
        saved.DecidedAt.Should().NotBeNull();
        VerifyNotified(Worker, "Leave Approved");
    }

    [Theory]
    [InlineData(2, Worker, false)] // own request
    [InlineData(2, Worker, true)] // own request of an admin
    [InlineData(2, Colleague, false)] // not the manager
    [InlineData(1, Worker, false)] // report of the requester
    [InlineData(2, Unlinked, false)]
    [InlineData(1, Unlinked, false)] // neither has a manager or an employee
    public async Task Decide_ByAnyoneElse_IsForbidden(int employeeId, int userId, bool isAdmin)
    {
        var id = await SeedAsync(employeeId);
        await FluentActions.Awaiting(() => _sut.ApproveAsync(id, userId, isAdmin)).Should().ThrowAsync<UnauthorizedAccessException>();
        await FluentActions.Awaiting(() => _sut.RejectAsync(id, userId, isAdmin, "no")).Should().ThrowAsync<UnauthorizedAccessException>();

        _context.ChangeTracker.Clear();
        (await _context.LeaveRequests.SingleAsync()).Status.Should().Be("Pending");
    }

    [Fact]
    public async Task Reject_NeedsAReason()
    {
        var id = await SeedAsync(2);
        await FluentActions.Awaiting(() => _sut.RejectAsync(id, Manager, false, " ")).Should().ThrowAsync<ArgumentException>();

        (await _sut.RejectAsync(id, Manager, false, " Too busy ")).Should()
            .BeEquivalentTo(new { Status = "Rejected", RejectionReason = "Too busy" });
        VerifyNotified(Worker, "Leave Rejected");
    }

    [Fact]
    public async Task Withdraw_OnlyByTheRequester()
    {
        var id = await SeedAsync(2);
        await FluentActions.Awaiting(() => _sut.WithdrawAsync(id, Manager)).Should().ThrowAsync<UnauthorizedAccessException>();
        await FluentActions.Awaiting(() => _sut.WithdrawAsync(id, Unlinked)).Should().ThrowAsync<UnauthorizedAccessException>();
        (await _sut.WithdrawAsync(id, Worker)).Status.Should().Be("Withdrawn");
    }

    [Theory]
    [InlineData("Approved")]
    [InlineData("Rejected")]
    [InlineData("Withdrawn")]
    public async Task ClosedRequest_CannotChangeAgain(string status)
    {
        var id = await SeedAsync(2, status);
        Func<Task>[] actions =
        [
            () => _sut.ApproveAsync(id, Manager, false),
            () => _sut.RejectAsync(id, Manager, false, "no"),
            () => _sut.WithdrawAsync(id, Worker)
        ];
        foreach (var action in actions)
            await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("*already processed*");
    }

    [Fact]
    public async Task TwoDecisionsAtTheSameTime_OnlyTheFirstIsSaved()
    {
        var id = await SeedAsync(2);
        await _context.LeaveRequests.SingleAsync(); // both have read it as pending

        await using var other = new ApplicationDbContext(_options);
        await CreateService(other).RejectAsync(id, Admin, true, "no");

        await FluentActions.Awaiting(() => _sut.ApproveAsync(id, Manager, false))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("*already processed*");
        await using var check = new ApplicationDbContext(_options);
        (await check.LeaveRequests.SingleAsync()).Status.Should().Be("Rejected");
        _notifications.Verify(n => n.CreateAsync(It.IsAny<CreateNotificationDto>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Pending_ShowsOnlyWhatTheUserCanDecide()
    {
        await SeedAsync(1);
        await SeedAsync(2, "Pending", 7, 7);
        await SeedAsync(3);
        await SeedAsync(3, "Approved", 1, 1);

        (await _sut.GetPendingAsync(Manager, false)).Select(r => r.EmployeeId).Should().Equal(3, 2);
        (await _sut.GetPendingAsync(Admin, true)).Select(r => r.EmployeeId).Should().Equal(1, 3, 2);
        (await _sut.GetPendingAsync(Manager, true)).Select(r => r.EmployeeId).Should().Equal(3, 2);
        (await _sut.GetPendingAsync(Worker, false)).Should().BeEmpty();
        (await _sut.GetPendingAsync(Unlinked, false)).Should().BeEmpty();
        (await _sut.GetMineAsync(Colleague)).Requests.Should().HaveCount(2).And.OnlyContain(r => r.EmployeeId == 3);
    }

    private LeaveService CreateService(ApplicationDbContext context) => new(
        new LeaveRequestRepository(context, NullLogger<LeaveRequestRepository>.Instance),
        new UserRepository(context, NullLogger<UserRepository>.Instance),
        _notifications.Object,
        NullLogger<LeaveService>.Instance);

    private Task<LeaveRequestDto> RequestAsync(int userId, int from = 0, int to = 0) =>
        _sut.CreateAsync(userId, new CreateLeaveRequestDto { Type = "Annual", StartDate = Monday.AddDays(from), EndDate = Monday.AddDays(to) });

    private async Task<int> SeedAsync(int employeeId, string status = "Pending", int from = 0, int to = 0)
    {
        var request = new LeaveRequest
        {
            EmployeeId = employeeId,
            Status = status,
            StartDate = Monday.AddDays(from),
            EndDate = Monday.AddDays(to),
            WorkingDays = 1
        };
        _context.Add(request);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return request.Id;
    }

    private void VerifyNotified(int userId, string title) =>
        _notifications.Verify(n => n.CreateAsync(
            It.Is<CreateNotificationDto>(d => d.UserId == userId.ToString() && d.Title == title && d.Type == "leave"),
            It.IsAny<CancellationToken>()), Times.Once);

    private static Employee CreateEmployee(int id, int? managerId = null) => new()
    {
        Id = id,
        ManagerId = managerId,
        FirstName = $"F{id}",
        LastName = $"L{id}",
        EmployeeNumber = $"E{id}",
        Email = $"e{id}@example.com"
    };

    private static User CreateUser(int id, int? employeeId, string role = "User") =>
        new() { Id = id, EmployeeId = employeeId, Name = $"u{id}", Email = $"u{id}@example.com", Role = role };
}
