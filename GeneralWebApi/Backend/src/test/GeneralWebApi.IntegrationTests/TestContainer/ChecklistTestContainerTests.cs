using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Onboarding;
using GeneralWebApi.DTOs.Notification;
using GeneralWebApi.DTOs.Onboarding;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Integration.Repository.OnboardingRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public sealed class ChecklistTestContainerTests
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);

    private readonly DbContextOptions<ApplicationDbContext> _options;
    private readonly string _key = Guid.NewGuid().ToString("N")[..8];
    private readonly List<CreateNotificationDto> _notifications = [];
    private int _number;

    public ChecklistTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(dbFixture.ConnectionString, o => o.EnableRetryOnFailure()).Options;
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(-30, true)]
    [InlineData(-31, false)] // Somebody who works here for long is only entered late
    public async Task NewEmployee_GetsOnboarding(int days, bool expected)
    {
        var id = await AddEmployeeAsync(hired: days);

        var lists = await ListsAsync(id);
        lists.Should().HaveCount(expected ? 1 : 0);
        if (!expected) return;
        lists[0].Kind.Should().Be(ChecklistKinds.Onboarding);
        lists[0].ReferenceDate.Should().Be(Today.AddDays(days));
        lists[0].Items.Should().HaveCount(ChecklistTemplates.For(ChecklistKinds.Onboarding).Count);
        lists[0].Items.Single(i => i.Key == "hiringNotice").DueDate.Should().Be(Today.AddDays(days - 1));
    }

    [Fact]
    public async Task TerminationDate_StartsMovesAndEndsOffboarding()
    {
        var id = await AddEmployeeAsync(hired: -500);

        await ChangeAsync(id, e => e.TerminationDate = DateTime.Today.AddDays(20));
        var list = (await ListsAsync(id)).Single();
        list.Kind.Should().Be(ChecklistKinds.Offboarding);
        var (done, open) = (list.Items.Single(i => i.Key == "handover"), list.Items.Single(i => i.Key == "accessRemoval"));
        await RunAsync(s => s.SetDoneAsync(list.Id, done.Id, true, 1, true));

        await ChangeAsync(id, e => e.TerminationDate = DateTime.Today.AddDays(27));
        list = (await ListsAsync(id)).Single();
        list.ReferenceDate.Should().Be(Today.AddDays(27));
        list.Items.Single(i => i.Id == open.Id).DueDate.Should().Be(Today.AddDays(27));
        list.Items.Single(i => i.Id == done.Id).DueDate.Should().Be(done.DueDate, "it is done already");

        await ChangeAsync(id, e => e.LastName += "x"); // Nothing about the dates
        (await ListsAsync(id)).Should().HaveCount(1);

        await ChangeAsync(id, e => e.TerminationDate = null); // Stays after all
        (await ListsAsync(id)).Should().BeEmpty();
    }

    [Fact]
    public async Task FinishedList_IsNotCreatedAgain_WhenTheDayIsCorrected()
    {
        var id = await AddEmployeeAsync(hired: -500);
        await ChangeAsync(id, e => e.TerminationDate = DateTime.Today);
        var list = (await ListsAsync(id)).Single();
        foreach (var item in list.Items)
            await RunAsync(s => s.SetDoneAsync(list.Id, item.Id, true, 1, true));

        await ChangeAsync(id, e => e.TerminationDate = DateTime.Today.AddDays(1));

        (await ListsAsync(id)).Should().ContainSingle().Which.ReferenceDate.Should().Be(Today);
        (await SearchAsync(1, true, new() { EmployeeId = id })).Items.Should().BeEmpty();
        (await SearchAsync(1, true, new() { EmployeeId = id, Completed = true })).Items.Single().Items.Should().OnlyContain(i => i.CompletedBy == "admin");
    }

    [Fact]
    public async Task DirectManager_SeesOnlyReports_AndDoesOnlyOwnItems()
    {
        var manager = await AddEmployeeAsync(hired: -500);
        var user = await AddUserAsync(manager);
        var report = await AddEmployeeAsync(hired: 5, manager);
        var other = await AddEmployeeAsync(hired: 5);

        var seen = (await SearchAsync(user, false, new() { PageSize = 50 })).Items;
        seen.Should().ContainSingle().Which.EmployeeId.Should().Be(report);
        seen.Single().Items.Should().OnlyContain(i => i.CanComplete == (i.Responsible == ChecklistResponsibles.Manager));

        var list = (await ListsAsync(report)).Single();
        await RunAsync(s => s.SetDoneAsync(list.Id, list.Items.First(i => i.Responsible == "Manager").Id, true, user, false));
        await Refused(list, list.Items.First(i => i.Responsible == "HR"));
        var otherList = (await ListsAsync(other)).Single();
        await Refused(otherList, otherList.Items.First(i => i.Responsible == "Manager"));

        Task Refused(Checklist of, ChecklistItem item) =>
            FluentActions.Awaiting(() => RunAsync(s => s.SetDoneAsync(of.Id, item.Id, true, user, false))).Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task AccountWithoutEmployee_SeesNothing()
    {
        await AddEmployeeAsync(hired: 5);
        var user = await AddUserAsync(null);
        (await SearchAsync(user, false, new())).TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task Start_NeedsADate_AndNoOpenList()
    {
        var id = await AddEmployeeAsync(hired: -500);
        await RunAsync(s => s.StartAsync(new() { EmployeeId = id, Kind = "Onboarding" }));
        await Refused("Onboarding", "*already has*");
        await Refused("Offboarding", "*termination date*");

        await RunAsync(async s => await s.DeleteAsync((await ListsAsync(id)).Single().Id));
        await RunAsync(s => s.StartAsync(new() { EmployeeId = id, Kind = "Onboarding" }));

        Task Refused(string kind, string message) =>
            FluentActions.Awaiting(() => RunAsync(s => s.StartAsync(new() { EmployeeId = id, Kind = kind }))).Should().ThrowAsync<InvalidOperationException>().WithMessage(message);
    }

    [Fact]
    public async Task Items_CanBeAddedAndRemoved()
    {
        var id = await AddEmployeeAsync(hired: 5);
        var list = (await ListsAsync(id)).Single();
        await RunAsync(s => s.AddItemAsync(list.Id, new() { Title = " Parking card ", Responsible = "HR", DueDate = Today }));
        await RunAsync(s => s.DeleteItemAsync(list.Id, list.Items[0].Id));

        var items = (await SearchAsync(1, true, new() { SearchTerm = _key })).Items.Single().Items;
        items.Should().HaveCount(list.Items.Count).And.Contain(i => i.Title == "Parking card" && i.Key == null);
        items.Should().BeInAscendingOrder(i => i.DueDate);
        await FluentActions.Awaiting(() => RunAsync(s => s.AddItemAsync(list.Id, new() { Title = " ", Responsible = "HR", DueDate = Today }))).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => RunAsync(s => s.DeleteItemAsync(list.Id, list.Items[0].Id))).Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task Reminder_IsSentOnce_ToThoseResponsible()
    {
        var manager = await AddEmployeeAsync(hired: -500);
        var user = (await AddUserAsync(manager)).ToString();
        var id = await AddEmployeeAsync(hired: 2, manager); // Due: the contract and, tomorrow, the notice and the equipment
        var list = (await ListsAsync(id)).Single();
        List<CreateNotificationDto> Sent() => _notifications.Where(n => n.SourceId == list.Id.ToString()).ToList();

        await RunAsync(s => s.RemindAsync());
        Sent().Should().ContainSingle(n => n.UserId == user).Which.Message.Should().StartWith("1 item ");
        Sent().Should().Contain(n => n.UserId != user && n.Message.StartsWith("2 items "));

        _notifications.Clear();
        await RunAsync(s => s.RemindAsync());
        Sent().Should().BeEmpty();

        await ChangeAsync(id, e => e.HireDate = DateTime.Today.AddDays(1)); // The new day is due again
        await RunAsync(s => s.RemindAsync());
        Sent().Should().Contain(n => n.UserId == user);
    }

    private async Task<int> AddEmployeeAsync(int hired, int? managerId = null)
    {
        await using var db = new ApplicationDbContext(_options);
        return (await Employees(db).AddAsync(new Employee
        {
            FirstName = "Anna", LastName = _key, EmployeeNumber = $"{_key}-{++_number}", Email = $"{_key}{_number}@test.local",
            HireDate = DateTime.Today.AddDays(hired), EmploymentStatus = "Active", EmploymentType = "FullTime", ManagerId = managerId
        })).Id;
    }

    private async Task<int> AddUserAsync(int? employeeId)
    {
        await using var db = new ApplicationDbContext(_options);
        var user = new User { Name = $"{_key}{++_number}", Email = "x", PasswordHash = "x", Role = "User", EmployeeId = employeeId };
        db.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    private async Task ChangeAsync(int id, Action<Employee> change)
    {
        await using var db = new ApplicationDbContext(_options);
        var employee = await Employees(db).GetByIdAsync(id);
        change(employee);
        await Employees(db).UpdateAsync(employee);
    }

    private async Task<List<Checklist>> ListsAsync(int employeeId)
    {
        await using var db = new ApplicationDbContext(_options);
        return await db.Checklists.AsNoTracking().Include(c => c.Items.OrderBy(i => i.SortOrder)).Where(c => c.EmployeeId == employeeId && !c.IsDeleted).ToListAsync();
    }

    private async Task<PagedResult<ChecklistDto>> SearchAsync(int userId, bool isHr, ChecklistSearchDto search)
    {
        await using var db = new ApplicationDbContext(_options);
        return await Service(db).SearchAsync(userId, isHr, search);
    }

    private async Task RunAsync(Func<ChecklistService, Task> action)
    {
        await using var db = new ApplicationDbContext(_options);
        await action(Service(db));
    }

    private ChecklistService Service(ApplicationDbContext db)
    {
        var notifications = new Mock<INotificationService>();
        notifications.Setup(n => n.CreateAsync(It.IsAny<CreateNotificationDto>(), It.IsAny<CancellationToken>()))
            .Callback((CreateNotificationDto n, CancellationToken _) => _notifications.Add(n));
        return new ChecklistService(new ChecklistRepository(db), Employees(db), new UserRepository(db, NullLogger<UserRepository>.Instance),
            notifications.Object, NullLogger<ChecklistService>.Instance);
    }

    private static EmployeeRepository Employees(ApplicationDbContext db) => new(db, NullLogger<EmployeeRepository>.Instance);
}
