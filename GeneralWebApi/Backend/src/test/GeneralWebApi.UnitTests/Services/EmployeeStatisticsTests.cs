using System.Text.Json;
using AutoMapper;
using FluentAssertions;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public class EmployeeStatisticsTests
{
    [Fact]
    public async Task Statistics_AreCalculatedOnce_AndSalariesAreRemovedOnlyForTheUserWhoMayNotSeeThem()
    {
        var repository = new Mock<IEmployeeRepository>();
        repository.Setup(r => r.GetStatisticsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new EmployeeStatisticsDto
            {
                Total = 3,
                Statuses = [new NamedCountDto("Active", 3)],
                Personal = new PersonalStatisticsDto { Salaries = [new SalaryStatisticsDto { Currency = "EUR", Average = 10 }] }
            });
        string? stored = null;
        var cache = new Mock<IRedisCacheService>();
        cache.Setup(c => c.GetAsync<EmployeeStatisticsDto>(It.IsAny<string>()))
            .ReturnsAsync(() => stored == null ? null : JsonSerializer.Deserialize<EmployeeStatisticsDto>(stored));
        cache.Setup(c => c.SetAsync(It.IsAny<string>(), It.IsAny<EmployeeStatisticsDto>(), It.IsAny<TimeSpan?>()))
            .Callback((string _, EmployeeStatisticsDto value, TimeSpan? _) => stored = JsonSerializer.Serialize(value))
            .Returns(Task.CompletedTask);
        var service = new EmployeeService(repository.Object, NullLogger<EmployeeService>.Instance, Mock.Of<IMapper>(), cache.Object);

        // The first request is of a normal user: the salaries must still be there for the manager after it
        var forUser = await service.GetStatisticsAsync(includePersonal: false);
        var forManager = await service.GetStatisticsAsync(includePersonal: true);
        var forUserFromCache = await service.GetStatisticsAsync(includePersonal: false);

        forUser.Total.Should().Be(3);
        forUser.Personal.Should().BeNull();
        forUserFromCache.Personal.Should().BeNull();
        forManager.Statuses.Should().Equal(new NamedCountDto("Active", 3));
        forManager.Personal!.Salaries.Single().Average.Should().Be(10);
        repository.Verify(r => r.GetStatisticsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
