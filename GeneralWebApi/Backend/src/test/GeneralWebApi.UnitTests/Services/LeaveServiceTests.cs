using FluentAssertions;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Domain.Entities.Settings;
using GeneralWebApi.DTOs.Leave;
using GeneralWebApi.DTOs.Notification;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Integration.Repository.LeaveRepository;
using GeneralWebApi.Integration.Repository.OutboxRepository;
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

    [Fact]
    public async Task Preview_ChecksWithoutSaving()
    {
        var request = new CreateLeaveRequestDto { Type = "Annual", StartDate = Monday, EndDate = Monday.AddDays(4), Reason = " Trip " };

        var preview = (await _sut.PreviewAsync(Worker, request))!;

        (preview.WorkingDays, preview.Reason).Should().Be((5m, "Trip"));
        _context.Set<LeaveRequest>().Should().BeEmpty();
        _notifications.VerifyNoOtherCalls();
        preview.DaysLeft.Should().Be((await _sut.GetMineAsync(Worker)).Balances.Concat(await _sut.GetBalancesAsync(2, Admin, true)).First(b => b.Year == 2027).RemainingDays - 5);

        await _sut.CreateAsync(Worker, request);
        await FluentActions.Awaiting(() => _sut.PreviewAsync(Worker, request)).Should().ThrowAsync<InvalidOperationException>(); // Overlaps
        (await _sut.PreviewAsync(Unlinked, request)).Should().BeNull();
    }

    [Theory]
    [InlineData(1, 1, 1)] // Monday
    [InlineData(1, 5, 5)] // Monday to Friday
    [InlineData(5, 8, 2)] // Friday to Monday
    [InlineData(6, 7, 0)] // weekend
    [InlineData(1, 14, 10)] // two weeks
    public void CountWorkingDays_SkipsWeekends(int start, int end, int expected)
    {
        LeaveRequest.CountWorkingDays(new(2027, 3, start), new(2027, 3, end), []).Should().Be(expected);
    }

    [Theory]
    [InlineData(2025, "2025-04-21")]
    [InlineData(2026, "2026-04-06")]
    [InlineData(2027, "2027-03-29")]
    [InlineData(2038, "2038-04-26")] // after 25 April
    public void Holidays_OfAYear(int year, string easterMonday)
    {
        var days = ItalianHolidays.Get(year).ToList();
        days.Should().BeInAscendingOrder(h => h.Date).And.HaveCount(year >= 2026 ? 12 : 11);
        days.Single(h => h.Key == "EasterMonday").Date.Should().Be(DateOnly.Parse(easterMonday));
        days.Any(h => h.Key == "SaintFrancis").Should().Be(year >= 2026);
    }

    [Theory]
    [InlineData("12-07", true)]
    [InlineData("02-29", true)]
    [InlineData("2027-12-24", true)]
    [InlineData("7/12", false)]
    [InlineData("13-01", false)]
    public void CompanyHoliday_HasADay(string day, bool valid)
    {
        new CompanyHoliday { Day = day, Name = "x" }.IsValid.Should().Be(valid);
        new CompanyHoliday { Day = "02-29", Name = "x" }.GetDate(2027).Should().BeNull();
    }

    [Theory]
    [InlineData("2027-10-04", "2027-10-05", 1)] // Monday, Saint Francis
    [InlineData("2027-12-06", "2027-12-10", 3)] // patron saint on Tuesday, Immaculate Conception on Wednesday
    [InlineData("2027-12-23", "2027-12-27", 2)] // the company is closed on the 24th
    [InlineData("2028-12-22", "2028-12-26", 1)] // Friday to Tuesday
    public async Task Create_DoesNotCountHolidays(string start, string end, int expected)
    {
        var created = await _sut.CreateAsync(Worker, new() { Type = "Annual", StartDate = DateOnly.Parse(start), EndDate = DateOnly.Parse(end) });
        created.WorkingDays.Should().Be(expected);
    }

    [Fact]
    public async Task HalfDays_CountHalf_AndTheOtherHalfStaysFree()
    {
        (await HalfAsync("Morning")).Should().BeEquivalentTo(new { WorkingDays = 0.5m, DayPart = "Morning" });
        await FluentActions.Awaiting(() => HalfAsync("Morning")).Should().ThrowAsync<InvalidOperationException>().WithMessage("*already have leave*");
        await FluentActions.Awaiting(() => RequestAsync(Worker)).Should().ThrowAsync<InvalidOperationException>().WithMessage("*already have leave*");
        await HalfAsync("Afternoon");
        await RequestAsync(Worker, 1, 3); // 4 of 5 days with the two halves
        await HalfAsync("Morning", 4);

        await FluentActions.Awaiting(() => RequestAsync(Worker, 7, 7)).Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Not enough annual leave in 2027: 1 days requested, 0.5 left");
        await HalfAsync("Afternoon", 7);

        await _sut.ApproveAsync(1, Manager, false);
        (await BalanceAsync()).UsedDays.Should().Be(0.5m);
        VerifyNotified(Worker, "Leave Approved");
    }

    [Theory]
    [InlineData("Night", 0, 0, "*must be one of*")]
    [InlineData("Morning", 0, 1, "*same day*")]
    [InlineData("Morning", 28, 28, "*no working day*")] // Easter Monday
    public async Task HalfDay_RefusesInvalidValues(string part, int from, int to, string message) =>
        await FluentActions.Awaiting(() => HalfAsync(part, from, to)).Should().ThrowAsync<ArgumentException>().WithMessage(message);

    [Fact]
    public async Task Create_SavesAPendingRequestAndNotifiesTheManager()
    {
        var created = await RequestAsync(Worker, 0, 6);

        created.Should().BeEquivalentTo(new { EmployeeId = 2, WorkingDays = 5, Status = "Pending", EmployeeName = "F2 L2" });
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
        if (status != "Approved")
            actions = [.. actions, () => _sut.CancelAsync(id, Manager, false)];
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

        (await PendingAsync(Manager, false)).Select(r => r.EmployeeId).Should().Equal(3, 2);
        (await PendingAsync(Admin, true)).Select(r => r.EmployeeId).Should().Equal(1, 3, 2);
        (await PendingAsync(Manager, true)).Select(r => r.EmployeeId).Should().Equal(3, 2);
        (await PendingAsync(Worker, false)).Should().BeEmpty();
        (await PendingAsync(Unlinked, false)).Should().BeEmpty();
        (await _sut.GetMineAsync(Colleague)).Requests.Should().HaveCount(2).And.OnlyContain(r => r.EmployeeId == 3);
    }

    [Fact]
    public async Task Annual_CannotExceedWhatIsLeft_PendingDaysIncluded()
    {
        await SeedAsync(2, "Approved", 0, 1, days: 2);
        await RequestAsync(Worker, 7, 8); // 2 of the 3 days left

        await FluentActions.Awaiting(() => RequestAsync(Worker, 14, 15)).Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Not enough annual leave in 2027: 2 days requested, 1 left");
        await RequestAsync(Worker, 14, 14);
        await RequestAsync(Worker, 21, 25, "Sick"); // has no limit
        await RequestAsync(Colleague, 0, 4); // nor do other people's days count
        (await _context.LeaveBalances.CountAsync()).Should().Be(0); // only approvals create it
    }

    [Fact]
    public async Task ApproveAndCancel_MoveTheUsedDays()
    {
        var start = DateTime.Today.Year + 1;
        var (first, second, sick) = (await SeedAsync(2, days: 2, year: start), await SeedAsync(2, from: 7, days: 3, year: start),
            await SeedAsync(2, from: 14, days: 4, year: start, type: "Sick"));

        await ApproveAsync(first);
        (await BalanceAsync()).Should().BeEquivalentTo(new { EmployeeId = 2, Year = start, EntitledDays = 5, UsedDays = 2, Version = 1 });
        await ApproveAsync(second);
        await ApproveAsync(sick);
        (await BalanceAsync()).Should().BeEquivalentTo(new { UsedDays = 5, Version = 2 });
        (await _sut.GetMineAsync(Worker)).Balances.Should().BeEquivalentTo([
            new { Year = start - 1, UsedDays = 0, PendingDays = 0, RemainingDays = 5 },
            new { Year = start, UsedDays = 5, PendingDays = 0, RemainingDays = 0 }]);

        await _sut.CancelAsync(second, Manager, false);
        await _sut.CancelAsync(sick, Manager, false);
        (await BalanceAsync()).UsedDays.Should().Be(2);
        VerifyNotified(Worker, "Leave Cancelled", Times.Exactly(2));

        async Task ApproveAsync(int id)
        {
            await _sut.ApproveAsync(id, Manager, false);
            _context.ChangeTracker.Clear();
        }
    }

    [Fact]
    public async Task Balance_StartsWithTheDaysApprovedBeforeItExisted()
    {
        var year = DateTime.Today.Year + 1;
        var old = await SeedAsync(2, "Approved", days: 2, year: year);
        await _sut.CancelAsync(old, Manager, false);
        (await BalanceAsync()).UsedDays.Should().Be(0);
    }

    [Fact]
    public async Task ListsToDecideOn_ShowTheDaysLeft()
    {
        var year = DateTime.Today.Year + 1;
        await SeedAsync(2, "Approved", days: 1, year: year);
        await SeedAsync(2, from: 7, days: 2, year: year); // if approved, 5 - 1 - 2
        await SeedAsync(2, from: 14, days: 3, year: year); // the other pending request does not count
        await SeedAsync(2, from: 21, year: year, type: "Sick");
        await SeedAsync(3, from: 28, year: year);
        await SeedAsync(3, from: 28, year: year + 1); // every year has its own balance

        async Task CheckAsync()
        {
            _context.ChangeTracker.Clear();
            (await PendingAsync(Manager, false)).Select(r => r.DaysLeft).Should().Equal(2, 1, null, 4, 4);
            (await UpcomingAsync(Manager, false)).Select(r => r.DaysLeft).Should().Equal(4);
        }
        await CheckAsync(); // without a stored balance
        _context.Add(new LeaveBalance { EmployeeId = 2, Year = year, EntitledDays = 5, UsedDays = 1 });
        await _context.SaveChangesAsync();
        await CheckAsync();
    }

    [Theory]
    [InlineData(Worker, false, true)]
    [InlineData(Manager, false, true)]
    [InlineData(Admin, true, true)]
    [InlineData(Colleague, false, false)]
    [InlineData(Unlinked, false, false)]
    public async Task Balances_OnlyForTheEmployeeTheManagerAndAdmins(int userId, bool isAdmin, bool visible)
    {
        var year = DateTime.Today.Year + 1;
        await SeedAsync(2, "Approved", days: 1, year: year);
        await SeedAsync(2, from: 7, days: 2, year: year);

        var balances = await _sut.GetBalancesAsync(2, userId, isAdmin);
        if (visible)
            balances.Should().BeEquivalentTo([
                new { Year = year - 1, EntitledDays = 5, UsedDays = 0, PendingDays = 0, RemainingDays = 5 },
                new { Year = year, EntitledDays = 5, UsedDays = 1, PendingDays = 2, RemainingDays = 2 }]);
        else
            balances.Should().BeEmpty();
    }

    [Fact]
    public async Task Approve_WithoutEnoughDays_SavesNothing()
    {
        await SeedAsync(2, "Approved", days: 4);
        var id = await SeedAsync(2, from: 7, days: 2);
        await FluentActions.Awaiting(() => _sut.ApproveAsync(id, Manager, false)).Should().ThrowAsync<InvalidOperationException>().WithMessage("Not enough*");

        _context.ChangeTracker.Clear();
        (await _context.LeaveRequests.SingleAsync(r => r.Id == id)).Status.Should().Be("Pending");
        (await _context.LeaveBalances.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Cancel_OnlyBeforeTheStart_AndNotTheOwnLeave()
    {
        var today = await SeedAsync(2, "Approved", start: DateOnly.FromDateTime(DateTime.Today));
        var tomorrow = await SeedAsync(2, "Approved", start: DateOnly.FromDateTime(DateTime.Today.AddDays(1)));

        await FluentActions.Awaiting(() => _sut.CancelAsync(today, Manager, false)).Should().ThrowAsync<InvalidOperationException>().WithMessage("*has started*");
        await FluentActions.Awaiting(() => _sut.CancelAsync(tomorrow, Worker, true)).Should().ThrowAsync<UnauthorizedAccessException>();
        (await UpcomingAsync(Manager, false)).Select(r => r.Id).Should().Equal(tomorrow);
        (await UpcomingAsync(Admin, true)).Should().ContainSingle();
        (await UpcomingAsync(Worker, false)).Should().BeEmpty();
        (await UpcomingAsync(Unlinked, false)).Should().BeEmpty();
        (await _sut.CancelAsync(tomorrow, Manager, false)).Status.Should().Be("Cancelled");
    }

    [Fact]
    public async Task Search_ShowsTheDirectReports_AndEverybodyToAnAdmin()
    {
        await SeedAsync(1, "Approved");
        await SeedAsync(2, "Rejected", 7, 7);
        await SeedAsync(3, "Pending", 1, 1);

        (await NamesAsync(Manager, false)).Should().Equal("F2 L2", "F3 L3");
        (await NamesAsync(Admin, true)).Should().Equal("F2 L2", "F3 L3", "F1 L1");
        (await NamesAsync(Worker, false)).Should().BeEmpty();
        (await NamesAsync(Unlinked, false)).Should().BeEmpty();
    }

    [Fact]
    public async Task Search_FiltersSortsAndPages()
    {
        await SeedAsync(2, "Approved", 0, 4, days: 5);
        await SeedAsync(3, "Pending", 7, 8, days: 2, type: "Sick");
        await SeedAsync(3, "Pending", 14, 14);

        (await DaysAsync(new() { SearchTerm = " F3 L" })).Should().Equal(1, 2);
        (await DaysAsync(new() { Type = "Sick" })).Should().Equal(2);
        (await DaysAsync(new() { Status = "Approved" })).Should().Equal(5);
        // one common day is enough
        (await DaysAsync(new() { From = Monday.AddDays(4), To = Monday.AddDays(7) })).Should().Equal(2, 5);
        (await DaysAsync(new() { From = Monday.AddDays(9) })).Should().Equal(1);
        (await DaysAsync(new() { To = Monday.AddDays(-1) })).Should().BeEmpty();
        (await DaysAsync(new() { SortBy = "workingDays" })).Should().Equal(1, 2, 5);
        (await DaysAsync(new() { SortBy = "employeeName", SortDescending = true })).Should().Equal(1, 2, 5);
        (await DaysAsync(new() { PageNumber = 2, PageSize = 2 })).Should().Equal(5);

        var page = await _sut.SearchAsync(Admin, true, new() { PageNumber = 0, PageSize = 1000 });
        page.Should().BeEquivalentTo(new { TotalCount = 3, PageNumber = 1, PageSize = 100 });
    }

    [Fact]
    public async Task Decisions_SaveAnEmail_WithTheRequest()
    {
        await _sut.RejectAsync(await SeedAsync(2, days: 2), Manager, false, "Too busy");
        var saved = await _context.OutboxMessages.AsNoTracking().SingleAsync();
        saved.Type.Should().Be("SendLeaveDecisionEmailMessage");
        saved.Payload.Should().Contain("e2@example.com").And.Contain("Rejected").And.Contain("Too busy");

        await _sut.ApproveAsync(await SeedAsync(3), Manager, false);
        await _sut.WithdrawAsync(await SeedAsync(2, from: 7), Worker); // no email about the own action
        (await _context.OutboxMessages.CountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task ListsToDecideOn_ArePagedSearchedAndSorted()
    {
        await SeedAsync(2, from: 14, days: 1);
        await SeedAsync(3, from: 7, days: 3);
        await SeedAsync(2, days: 2);

        (await DaysAsync(new() { PageSize = 2 })).Should().Equal(2, 3); // What starts first
        (await DaysAsync(new() { PageNumber = 2, PageSize = 2 })).Should().Equal(1);
        (await DaysAsync(new() { SortBy = "workingDays", SortDescending = true })).Should().Equal(3, 2, 1);
        var worker = (await PendingAsync(Admin, true)).First(r => r.EmployeeId == 2).EmployeeName;
        (await DaysAsync(new() { SearchTerm = worker })).Should().Equal(2, 1);

        var page = await _sut.GetPendingAsync(Manager, false, new() { PageNumber = 0, PageSize = 1000 });
        page.Should().BeEquivalentTo(new { TotalCount = 3, PageNumber = 1, PageSize = 100 });

        async Task<List<decimal>> DaysAsync(LeaveListDto list) =>
            (await _sut.GetPendingAsync(Admin, true, list)).Items.Select(r => r.WorkingDays).ToList();
    }

    private async Task<List<LeaveRequestDto>> PendingAsync(int userId, bool isAdmin) =>
        (await _sut.GetPendingAsync(userId, isAdmin, new LeaveListDto())).Items;

    private async Task<List<LeaveRequestDto>> UpcomingAsync(int userId, bool isAdmin) =>
        (await _sut.GetUpcomingAsync(userId, isAdmin, new LeaveListDto())).Items;

    private async Task<List<string>> NamesAsync(int userId, bool isAdmin) =>
        (await _sut.SearchAsync(userId, isAdmin, new LeaveSearchDto())).Items.Select(r => r.EmployeeName).ToList();

    private async Task<List<decimal>> DaysAsync(LeaveSearchDto search) =>
        (await _sut.SearchAsync(Admin, true, search)).Items.Select(r => r.WorkingDays).ToList();

    private Task<LeaveBalance> BalanceAsync() => _context.LeaveBalances.AsNoTracking().SingleAsync();

    private static readonly CompanySettings Settings = new()
    {
        AnnualLeaveDays = 5,
        CompanyHolidays = [new() { Day = "12-07", Name = "Sant'Ambrogio" }, new() { Day = "2027-12-24", Name = "Closed" }]
    };

    private LeaveService CreateService(ApplicationDbContext context) => new(
        new LeaveRequestRepository(context, NullLogger<LeaveRequestRepository>.Instance),
        new LeaveBalanceRepository(context, NullLogger<LeaveBalanceRepository>.Instance),
        new EmployeeRepository(context, NullLogger<EmployeeRepository>.Instance),
        new UserRepository(context, NullLogger<UserRepository>.Instance),
        new OutboxRepository(context, NullLogger<OutboxRepository>.Instance),
        _notifications.Object,
        Mock.Of<ICompanySettingsService>(s => s.GetAsync(It.IsAny<CancellationToken>()) == Task.FromResult(Settings)),
        NullLogger<LeaveService>.Instance);

    private Task<LeaveRequestDto> RequestAsync(int userId, int from = 0, int to = 0, string type = "Annual") =>
        _sut.CreateAsync(userId, new CreateLeaveRequestDto { Type = type, StartDate = Monday.AddDays(from), EndDate = Monday.AddDays(to) });

    private Task<LeaveRequestDto> HalfAsync(string part, int from = 0, int? to = null) => _sut.CreateAsync(Worker, new CreateLeaveRequestDto
    {
        Type = "Annual",
        StartDate = Monday.AddDays(from),
        EndDate = Monday.AddDays(to ?? from),
        DayPart = part
    });

    private async Task<int> SeedAsync(int employeeId, string status = "Pending", int from = 0, int to = 0,
        int days = 1, string type = "Annual", int? year = null, DateOnly? start = null)
    {
        var first = start ?? (year.HasValue ? new DateOnly(year.Value, 3, 1) : Monday);
        var request = new LeaveRequest
        {
            EmployeeId = employeeId,
            Status = status,
            Type = type,
            StartDate = first.AddDays(from),
            EndDate = first.AddDays(Math.Max(from, to)),
            WorkingDays = days
        };
        _context.Add(request);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return request.Id;
    }

    private void VerifyNotified(int userId, string title, Times? times = null) =>
        _notifications.Verify(n => n.CreateAsync(
            It.Is<CreateNotificationDto>(d => d.UserId == userId.ToString() && d.Title == title && d.Type == "leave"),
            It.IsAny<CancellationToken>()), times ?? Times.Once());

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
