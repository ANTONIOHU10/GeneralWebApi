using FluentAssertions;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public class WorkforceTrendServiceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LeaveSalariesAndContracts_AreOnlyForThoseWhoMaySeeThem(bool includePersonal)
    {
        var repository = new Mock<IWorkforceTrendRepository>();
        repository.Setup(r => r.GetAsync(It.IsAny<WorkforceTrendFilter>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WorkforceTrendDto
            {
                SalaryCurrency = "EUR",
                Groups = [new() { Headcount = [1, 2], LeaveDays = [1], SalarySum = [10], SalaryCount = [1], EndingContracts = [1], Benefits = [1] }]
            });
        var service = new WorkforceTrendService(repository.Object, Mock.Of<IRedisCacheService>());

        var trend = await service.GetAsync(new(WorkforceSplit.None, null, " "), includePersonal);

        var group = trend.Groups.Single();
        group.Headcount.Should().Equal(1, 2);
        new object?[] { trend.SalaryCurrency, group.LeaveDays, group.SalarySum, group.SalaryCount, group.EndingContracts, group.Benefits }
            .Should().OnlyContain(value => value != null == includePersonal);
        repository.Verify(r => r.GetAsync(new(WorkforceSplit.None, null, null), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()));
    }
}
