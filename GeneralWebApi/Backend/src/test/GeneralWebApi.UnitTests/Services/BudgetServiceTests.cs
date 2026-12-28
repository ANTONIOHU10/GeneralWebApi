using FluentAssertions;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities.Budgets;
using GeneralWebApi.DTOs.Budgets;
using GeneralWebApi.Integration.Repository.BudgetsRepository;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public class BudgetServiceTests
{
    private readonly Mock<IBudgetRepository> _repository = new();
    private readonly Mock<ICompanySettingsService> _settings = new();
    private readonly BudgetService _service;

    public BudgetServiceTests()
    {
        _service = new BudgetService(_repository.Object, _settings.Object);
        _settings.Setup(s => s.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new CompanySettings { ContributionPercent = 30 });
        _repository.Setup(r => r.GetDepartmentIdsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([1, 2]);
        _repository.Setup(r => r.TrySaveAsync(It.IsAny<Budget>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
    }

    private static decimal[] Months(decimal first, decimal others = 0) => [first, .. Enumerable.Repeat(others, 11)];

    private static SaveBudgetDto New(decimal total, int version, params SaveDepartmentBudgetDto[] departments) =>
        new() { Total = total, Version = version, Departments = [.. departments] };

    [Fact]
    public async Task Contributions_AreAPercentageOfTheSalaries()
    {
        _repository.Setup(r => r.GetWithCostsAsync(2027, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BudgetDto { Departments = [new() { Salaries = Months(1000.005m), Benefits = Months(50) }] });

        var result = await _service.GetAsync(2027);

        result.ContributionPercent.Should().Be(30);
        var department = result.Departments.Single();
        (department.Salaries[0], department.Contributions[0], department.Benefits[0]).Should().Be((1000.00m, 300.00m, 50m));
    }

    [Fact]
    public async Task Save_New_KeepsOnlyMonthsWithAnAmount()
    {
        Budget? added = null;
        _repository.Setup(r => r.Add(It.IsAny<Budget>())).Callback<Budget>(b => added = b);
        _repository.Setup(r => r.GetCurrencyAsync(It.IsAny<CancellationToken>())).ReturnsAsync("CHF");

        await _service.SaveAsync(2027, New(1000, 0, new(1, Months(400)), new(2, Months(50, 50))));

        (added!.Year, added.Total, added.Currency, added.Departments.Count).Should().Be((2027, 1000, "CHF", 13));
        added.Departments.Single(d => d.DepartmentId == 1).Should().BeEquivalentTo(new { Month = 1, Amount = 400 });
    }

    [Fact]
    public async Task Save_Existing_ChangesAddsAndRemoves_AndADeletedDepartmentCanStay()
    {
        var budget = new Budget
        {
            Year = 2027, Total = 500, Version = 3,
            Departments = [new() { DepartmentId = 9, Month = 1, Amount = 100 }, new() { DepartmentId = 9, Month = 2, Amount = 100 }]
        };
        _repository.Setup(r => r.FindAsync(2027, It.IsAny<CancellationToken>())).ReturnsAsync(budget);

        await _service.SaveAsync(2027, New(600, 3, new(9, Months(150)), new(1, Months(20))));

        budget.Total.Should().Be(600);
        budget.Departments.Select(d => (d.DepartmentId, d.Month, d.Amount)).Should().BeEquivalentTo([(9, 1, 150m), (1, 1, 20m)]);
        await _service.Invoking(s => s.SaveAsync(2027, New(600, 2))).Should().ThrowAsync<InvalidOperationException>();
    }

    public static TheoryData<int, SaveBudgetDto> Wrong => new()
    {
        { 1999, New(100, 0) },
        { 2027, New(0, 0) },
        { 2027, New(100, 0, new SaveDepartmentBudgetDto(1, [1, 2])) },
        { 2027, New(100, 0, new SaveDepartmentBudgetDto(1, null!)) },
        { 2027, New(100, 0, new SaveDepartmentBudgetDto(1, Months(-1))) },
        { 2027, New(100, 0, new SaveDepartmentBudgetDto(1, Months(1)), new SaveDepartmentBudgetDto(1, Months(1))) },
        { 2027, New(100, 0, new SaveDepartmentBudgetDto(1, Months(60)), new SaveDepartmentBudgetDto(2, Months(40.01m))) }
    };

    [Theory]
    [MemberData(nameof(Wrong))]
    public async Task Save_WrongValues_AreRefused(int year, SaveBudgetDto dto)
    {
        await _service.Invoking(s => s.SaveAsync(year, dto)).Should().ThrowAsync<ArgumentException>();
        _repository.Verify(r => r.TrySaveAsync(It.IsAny<Budget>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Save_UnknownDepartment_IsNotFound() =>
        await _service.Invoking(s => s.SaveAsync(2027, New(100, 0, new SaveDepartmentBudgetDto(7, Months(1))))).Should().ThrowAsync<KeyNotFoundException>();
}
