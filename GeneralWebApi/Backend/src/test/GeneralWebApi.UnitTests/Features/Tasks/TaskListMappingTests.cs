using AutoMapper;
using FluentAssertions;
using GeneralWebApi.Application.Mappings;
using GeneralWebApi.DTOs.Task;
using Microsoft.Extensions.Logging.Abstractions;
using TaskEntity = GeneralWebApi.Domain.Entities.Tasks.Task;

namespace GeneralWebApi.UnitTests.Features.Tasks;

public sealed class TaskListMappingTests
{
    [Fact]
    public void ListItem_ContainsTheDescription()
    {
        var mapper = new MapperConfiguration(
            config => config.AddProfile<TaskMappingProfile>(), NullLoggerFactory.Instance).CreateMapper();

        var item = mapper.Map<TaskListDto>(new TaskEntity { Title = "Call Anna", Description = "About the badge" });

        item.Title.Should().Be("Call Anna");
        item.Description.Should().Be("About the badge");
    }
}
