using System.Text.Json;
using FluentAssertions;
using GeneralWebApi.Application.Features.Budgets.Queries;
using GeneralWebApi.Application.Features.Employees.Queries;
using GeneralWebApi.Application.Features.Leave.Queries;
using GeneralWebApi.Application.Features.Onboarding.Queries;
using GeneralWebApi.Application.Features.Projects.Queries;
using GeneralWebApi.Application.Features.Tasks.Commands;
using GeneralWebApi.Application.Features.Tasks.Handlers;
using GeneralWebApi.Application.Services.Assistant.Tools;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.DTOs.Assistant;
using GeneralWebApi.DTOs.Budgets;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.DTOs.Leave;
using GeneralWebApi.DTOs.Onboarding;
using GeneralWebApi.DTOs.Projects;
using GeneralWebApi.DTOs.Task;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.RagEvaluation;
using MediatR;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public class MoreAssistantToolsTests
{
    private static readonly DateOnly Wednesday = new(2027, 3, 10);
    private static readonly AssistantUser User = new(7, "User");
    private readonly Mock<IMediator> _mediator = new();

    [Fact]
    public void BudgetsAndMissingData_AreOnlyOfferedToManagersAndAdmins()
    {
        var tools = AnswerRun.AllTools();
        string[] budgets = ["get_department_budget", "get_projects", "get_missing_data"];

        AnswerRun.For(tools, "User").Select(t => t.Name).Should().NotContain(budgets);
        AnswerRun.For(tools, "Manager").Select(t => t.Name).Should().Contain(budgets);
        AnswerRun.For(tools, "Admin").Should().HaveCount(tools.Count);
    }

    [Theory]
    [InlineData("""{"when":"next_week"}""", "", "2027-03-15", "2027-03-21")]
    [InlineData("""{"when":"this_month"}""", "", "2027-03-01", "2027-03-31")]
    [InlineData("""{"when":"next_month"}""", "", "2027-04-01", "2027-04-30")]
    [InlineData("""{"when":"tomorrow"}""", "", "2027-03-11", "2027-03-11")]
    [InlineData("""{"date":"2027-06-07"}""", "on 7 June", "2027-06-07", "2027-06-07")]
    [InlineData("""{"date":"2027-06-07","when":"next_week"}""", "next week", "2027-03-15", "2027-03-21")] // The date was not said
    public void ReadPeriod_CalculatesTheDays(string arguments, string question, string from, string to) =>
        ToolDays.ReadPeriod(Arguments(arguments), question, Wednesday).Should().Be((DateOnly.Parse(from), DateOnly.Parse(to)));

    [Theory]
    [InlineData("engineering", "Engineering")]
    [InlineData("Support", "Customer Support")]
    [InlineData("Sales", "Sales")] // Not the one of Sales Italy
    [InlineData("Ital", null)] // Two are similar
    [InlineData("Kitchen", null)]
    public async Task Budget_IsOfTheNamedDepartment_OrNamesThoseToChooseFrom(string named, string? expected)
    {
        BudgetReturns(Department(1, "Engineering", 100, 80), Department(2, "Customer Support", 100, 80), Department(3, "Sales", 100, 80),
            Department(4, "Sales Italy", 100, 80), Department(5, "Marketing Italy", 100, 80));

        var result = await new DepartmentBudgetTool(_mediator.Object).RunAsync(Arguments($$"""{"department":"{{named}}"}"""), "?", User, default);

        result.Budget?.Rows.Single().Name.Should().Be(expected);
        (result.DepartmentNames != null).Should().Be(expected == null);
    }

    [Fact]
    public async Task Budget_OfTheCompany_StartsWithTheDepartmentsThatHaveTheLeastLeft()
    {
        BudgetReturns(Department(1, "Good", 100, 80), Department(2, "Over", 100, 130), Department(3, "Empty", 0, 0));

        var result = await new DepartmentBudgetTool(_mediator.Object).RunAsync(Arguments("{}"), "?", User, default);

        result.Budget!.Rows.Should().Equal(
            new AssistantBudgetRowDto("Company", "", 5000, 210 * 3, 210 * 12),
            new AssistantBudgetRowDto("Department", "Over", 1200, 130 * 3, 130 * 12),
            new AssistantBudgetRowDto("Department", "Good", 1200, 80 * 3, 80 * 12));
    }

    [Fact]
    public async Task Projects_OverBudget_AreLookedForOnEveryPage()
    {
        var all = Enumerable.Range(1, 150).Select(id => new ProjectDto { Id = id, Budget = 100, ExpectedCost = id is 3 or 120 ? 100 + id : 100 }).ToList();
        _mediator.Setup(m => m.Send(It.IsAny<SearchProjectsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((SearchProjectsQuery q, CancellationToken _) => new PagedResult<ProjectDto>(all.Skip((q.PageNumber - 1) * q.PageSize).Take(q.PageSize).ToList(), all.Count, q.PageNumber, q.PageSize));

        var result = await new ProjectsTool(_mediator.Object).RunAsync(Arguments("""{"over_budget":true}"""), "?", User, default);

        result.Projects!.Select(p => p.Id).Should().Equal(120, 3);
        result.Total.Should().Be(2);
    }

    [Fact]
    public async Task Statistics_ByCity_AreNotForUsers_AndHideWhereFewPeopleLive()
    {
        _mediator.Setup(m => m.Send(new GetWorkforceTrendQuery(new WorkforceTrendFilter(WorkforceSplit.City, null, null), false), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new WorkforceTrendDto { Groups = [City("Milan", 0, 3), City("Turin", 1, 2), City("Rome", 2, 1), City("", 3, 1), City("", null, 4)] });
        var tool = new StatisticsTool(_mediator.Object, Mock.Of<IDepartmentRepository>());

        var forUser = await tool.RunAsync(Arguments("""{"group_by":"City"}"""), "?", User, default);
        (forUser.IsPrivate, forUser.Statistics).Should().Be((true, null));
        _mediator.VerifyNoOtherCalls();

        var groups = (await tool.RunAsync(Arguments("""{"group_by":"city"}"""), "?", new(1, "Manager"), default)).Statistics!.Groups;
        groups.Select(g => (g.Name, g.Rank, g.Headcount[^1])).Should().Equal(("Milan", 0, 3), ("", 3, 1), ("", null, 7));

        static WorkforceTrendGroupDto City(string name, int? rank, int people) => new() { Name = name, Rank = rank, Headcount = [0, people], Hires = [people], Leavers = [0] };
    }

    [Fact]
    public async Task FindEmployees_AsksWhichDepartment_InsteadOfShowingEverybody()
    {
        var departments = new Mock<IDepartmentRepository>();
        departments.Setup(d => d.GetPagedAsync(1, It.IsAny<int>(), null, null, null, It.IsAny<string?>(), null, null, "name", false, It.IsAny<CancellationToken>()))
            .ReturnsAsync((int _, int _, string? _, string? _, string? _, string? name, int? _, int? _, string? _, bool _, CancellationToken _) =>
                new PagedResult<Department>(name is null or "Sales" ? [new Department { Id = 3, Name = "Sales" }] : [], 1, 1, 10));
        var directory = new Mock<IEmployeeDirectoryRepository>(MockBehavior.Strict);
        directory.Setup(d => d.FindAsync("Anna", 3, null, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedResult<EmployeeDirectoryRowDto>([new(1, "Anna Neri", "Sales", null, null, "a@example.com", null)], 1, 1, 10));
        var tool = new FindEmployeesTool(directory.Object, departments.Object);

        (await tool.RunAsync(Arguments("""{"name":"Anna","department":"Sales"}"""), "?", User, default)).People.Should().ContainSingle();
        (await tool.RunAsync(Arguments("""{"department":"Kitchen"}"""), "?", User, default)).DepartmentNames.Should().Equal("Sales");
    }

    [Fact]
    public async Task Statistics_HaveNoPersonalFigures()
    {
        var departments = new Mock<IDepartmentRepository>();
        departments.Setup(d => d.GetPagedAsync(1, It.IsAny<int>(), null, null, null, "Sales", null, null, "name", false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedResult<Department>([new Department { Id = 3, Name = "Sales" }], 1, 1, 10));

        await new StatisticsTool(_mediator.Object, departments.Object).RunAsync(Arguments("""{"department":"Sales"}"""), "?", new(1, "Admin"), default);

        _mediator.Verify(m => m.Send(new GetWorkforceTrendQuery(new WorkforceTrendFilter(WorkforceSplit.None, 3, null), false), It.IsAny<CancellationToken>()));
    }

    [Theory]
    [InlineData("User", false)]
    [InlineData("Manager", true)]
    [InlineData("Admin", true)]
    public async Task TeamLeave_IsNeverTheWholeCompany_AndChecklistsFollowThePage(string role, bool isHr)
    {
        _mediator.Setup(m => m.Send(It.Is<SearchLeaveQuery>(q => q.UserId == 7 && !q.IsAdmin && q.SearchDto.Status == "Pending" && q.SearchDto.From == null), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedResult<LeaveSearchRowDto>([new() { Id = 1 }], 1, 1, 20));
        _mediator.Setup(m => m.Send(It.Is<SearchChecklistsQuery>(q => q.UserId == 7 && q.IsHr == isHr), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedResult<ChecklistDto>([new() { Id = 2 }], 1, 1, 10));

        (await new TeamLeaveTool(_mediator.Object).RunAsync(Arguments("""{"status":"Pending"}"""), "?", new(7, role), default)).TeamLeave.Should().ContainSingle();
        (await new ChecklistsTool(_mediator.Object).RunAsync(Arguments("{}"), "?", new(7, role), default)).Checklists.Should().ContainSingle();
    }

    [Fact]
    public async Task Withdraw_ShowsOnlyWhatIsStillOpen_AndChangesNothing()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        _mediator.Setup(m => m.Send(It.Is<GetMyLeaveQuery>(q => q.UserId == 7), It.IsAny<CancellationToken>())).ReturnsAsync(new MyLeaveDto
        {
            HasEmployee = true,
            Requests = [Leave(1, "Approved", today.AddDays(1)), Leave(2, "Pending", today.AddDays(60)), Leave(3, "Rejected", today.AddDays(1)), Leave(4, "Approved", today.AddDays(-9)), Leave(5, "Pending", today.AddDays(1))]
        });
        var tool = new WithdrawLeaveTool(_mediator.Object);

        (await tool.RunAsync(Arguments("{}"), "?", User, default)).Requests!.Select(r => r.Id).Should().Equal(1, 5, 2);
        (await tool.RunAsync(Arguments("""{"when":"tomorrow"}"""), "?", User, default)).Requests!.Select(r => r.Id).Should().Equal(1, 5);
        _mediator.Verify(m => m.Send(It.IsAny<GetMyLeaveQuery>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        _mediator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Task_IsCreatedOnlyOnceAndOnlyForWhoAsked()
    {
        var proposals = new Proposals<CreateTaskDto>(() => DateTime.UtcNow);
        _mediator.Setup(m => m.Send(It.IsAny<CreateTaskCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(new TaskDto { Id = 9 });

        var result = await new CreateTaskTool(proposals).RunAsync(Arguments("""{"title":" Report ","due":"tomorrow"}"""), "?", User, default);

        (result.Task!.Title, result.Task.DueDate).Should().Be(("Report", DateOnly.FromDateTime(DateTime.Today).AddDays(1)));
        _mediator.VerifyNoOtherCalls();
        await FluentActions.Awaiting(() => ConfirmAsync(8)).Should().ThrowAsync<InvalidOperationException>();
        (await ConfirmAsync(7)).Id.Should().Be(9);
        await FluentActions.Awaiting(() => ConfirmAsync(7)).Should().ThrowAsync<InvalidOperationException>();
        _mediator.Verify(m => m.Send(It.Is<CreateTaskCommand>(c => c.CreateTaskDto.Title == "Report"), It.IsAny<CancellationToken>()), Times.Once);

        Task<TaskDto> ConfirmAsync(int userId) =>
            new ConfirmTaskProposalCommandHandler(proposals, _mediator.Object).Handle(new ConfirmTaskProposalCommand { ProposalId = result.Task.Id, UserId = userId }, default);
    }

    [Fact]
    public async Task Task_WithoutATitle_HasNothingToConfirm() =>
        (await new CreateTaskTool(new Proposals<CreateTaskDto>(() => DateTime.UtcNow)).RunAsync(Arguments("""{"due":"tomorrow"}"""), "?", User, default)).Task.Should().BeNull();

    private void BudgetReturns(params DepartmentCostDto[] departments) =>
        _mediator.Setup(m => m.Send(It.IsAny<GetBudgetQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BudgetDto { Total = 5000, Currency = "EUR", MonthsBegun = 3, Departments = [.. departments] });

    private static DepartmentCostDto Department(int id, string name, decimal budget, decimal cost) =>
        new() { DepartmentId = id, Name = name, Budget = Months(budget), Salaries = Months(cost) };

    private static decimal[] Months(decimal value) => Enumerable.Repeat(value, 12).ToArray();

    private static LeaveRequestDto Leave(int id, string status, DateOnly day) => new() { Id = id, Status = status, StartDate = day, EndDate = day };

    private static Dictionary<string, JsonElement> Arguments(string json) => JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!;
}
