using FluentAssertions;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Projects;
using GeneralWebApi.DTOs.Projects;
using GeneralWebApi.Integration.Repository.BudgetsRepository;
using GeneralWebApi.Integration.Repository.ProjectsRepository;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public class ProjectServiceTests
{
    private static readonly DateOnly Start = new(2027, 1, 1);
    private static readonly DateOnly End = new(2027, 6, 30);

    private readonly Mock<IProjectRepository> _repository = new();
    private readonly ProjectService _service;
    private readonly Project _project = new() { Id = 1, Name = "Portal", StartDate = Start, EndDate = End, Budget = 1000, Currency = "EUR", Version = 2 };

    public ProjectServiceTests()
    {
        var settings = new Mock<ICompanySettingsService>();
        settings.Setup(s => s.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new CompanySettings { ContributionPercent = 30 });
        _repository.Setup(r => r.FindAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(_project);
        _repository.Setup(r => r.GetAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(_project);
        _repository.Setup(r => r.FindEmployeeAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new Employee { Id = 7 });
        _repository.Setup(r => r.TrySaveAsync(It.IsAny<Project>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _service = new ProjectService(_repository.Object, Mock.Of<IBudgetRepository>(), settings.Object);
    }

    private static ProjectAssignment New(int percent, DateOnly from, DateOnly until, int id = 0) => new()
    {
        Id = id, EmployeeId = 7, Percent = percent, StartDate = from, EndDate = until, Employee = new Employee { FirstName = "Anna", LastName = "Rossi" }
    };

    [Fact]
    public void HighestPercent_IsThatOfTheBusiestDay()
    {
        ProjectAssignment[] all = [New(50, new(2027, 1, 1), new(2027, 3, 31)), New(30, new(2027, 3, 31), new(2027, 5, 31)), New(60, new(2027, 4, 1), new(2027, 4, 30))];
        ProjectAssignment.GetHighestPercent(all, new(2027, 1, 1), new(2027, 12, 31)).Should().Be(90);
        ProjectAssignment.GetHighestPercent(all, new(2027, 1, 1), new(2027, 3, 31)).Should().Be(80);
        ProjectAssignment.GetHighestPercent(all, new(2027, 5, 1), new(2027, 5, 1)).Should().Be(30);
        ProjectAssignment.GetHighestPercent([], new(2027, 5, 1), new(2027, 5, 1)).Should().Be(0);
    }

    [Fact]
    public async Task Costs_AreAddedUp_WithTheContributionsOnlyOnSalaries()
    {
        _project.Assignments = [New(50, Start, End, id: 1), New(50, Start, End, id: 2)];
        _repository.Setup(r => r.GetCostsAsync(It.IsAny<IReadOnlyCollection<Project>>(), It.IsAny<CancellationToken>())).ReturnsAsync(
            [new(1, 1, [100, 100, 0, 0, 0, 0], [10, 0, 0, 0, 0, 0]), new(1, 2, [0, 200, 0, 0, 0, 0], [0, 0, 0, 0, 0, 0])]);

        var result = await _service.GetAsync(1);

        result.Salaries.Should().Equal(100, 300, 0, 0, 0, 0);
        result.Contributions.Should().Equal(30, 90, 0, 0, 0, 0);
        result.Benefits[0].Should().Be(10);
        (result.ExpectedCost, result.EmployeeCount).Should().Be((530, 1));
        result.Assignments.Select(a => a.ExpectedCost).Should().Equal(270, 260);
    }

    public static TheoryData<string, decimal, DateOnly, DateOnly> Wrong => new()
    {
        { " ", 1, Start, End },
        { new string('x', 101), 1, Start, End },
        { "x", 0, Start, End },
        { "x", 1, End, Start },
        { "x", 1, Start, Start.AddYears(10) },
        { "x", 1, default, End }
    };

    [Theory]
    [MemberData(nameof(Wrong))]
    public async Task Save_WrongValues_AreRefused(string name, decimal budget, DateOnly from, DateOnly until) =>
        await _service.Invoking(s => s.SaveAsync(null, new() { Name = name, Budget = budget, StartDate = from, EndDate = until }))
            .Should().ThrowAsync<ArgumentException>();

    [Fact]
    public async Task AProjectWithEmployees_CannotBecomeShorterThanTheirPeriods_OrBeDeleted()
    {
        _project.Assignments = [New(50, Start, End)];
        await _service.Invoking(s => s.SaveAsync(1, new() { Name = "x", Budget = 1, StartDate = Start, EndDate = End.AddDays(-1), Version = 2 }))
            .Should().ThrowAsync<InvalidOperationException>();
        await _service.Invoking(s => s.DeleteAsync(1)).Should().ThrowAsync<InvalidOperationException>();
        await _service.SaveAsync(1, new() { Name = "x", Budget = 1, StartDate = Start, EndDate = End.AddDays(1), Version = 2 });

        _project.Assignments = [];
        await _service.DeleteAsync(1);
        _project.IsDeleted.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 1, 6)]
    [InlineData(101, 1, 6)]
    [InlineData(50, 1, 7)] // After the end of the project
    [InlineData(50, 3, 2)]
    public async Task Assign_WrongValues_AreRefused(int percent, int firstMonth, int lastMonth) =>
        await _service.Invoking(s => s.SaveAssignmentAsync(null, new()
        {
            ProjectId = 1, EmployeeId = 7, Percent = percent, StartDate = new(2027, firstMonth, 1), EndDate = new(2027, lastMonth, 28)
        })).Should().ThrowAsync<ArgumentException>();

    [Theory]
    [InlineData(AssignmentSaveResult.MoreThanAllTime, "*100 %*")]
    [InlineData(AssignmentSaveResult.ChangedBySomeoneElse, "Someone else*")]
    public async Task Assign_WhatTheRepositoryRefuses_IsExplained(AssignmentSaveResult answer, string message)
    {
        _repository.Setup(r => r.TrySaveAsync(It.IsAny<ProjectAssignment>(), 0, It.IsAny<CancellationToken>())).ReturnsAsync(answer);
        await _service.Invoking(s => s.SaveAssignmentAsync(null, new() { ProjectId = 1, EmployeeId = 7, Percent = 50, StartDate = Start, EndDate = End }))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage(message);
        await _service.Invoking(s => s.SaveAssignmentAsync(null, new() { ProjectId = 1, EmployeeId = 8, Percent = 50, StartDate = Start, EndDate = End }))
            .Should().ThrowAsync<KeyNotFoundException>();
    }
}
