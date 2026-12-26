using FluentAssertions;
using GeneralWebApi.Application.Extensions;
using GeneralWebApi.Application.Services;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace GeneralWebApi.UnitTests.Extensions;

public class HandlerRegistrationTests
{
    [Fact]
    public void EveryHandler_IsRegisteredOnce()
    {
        var services = new ServiceCollection();
        services.AddCSVExport();

        var expected = typeof(EmployeeService).Assembly.GetTypes()
            .Where(type => type is { IsAbstract: false, IsGenericTypeDefinition: false })
            .SelectMany(type => type.GetInterfaces())
            .Where(IsHandler)
            .ToList();

        expected.Should().NotBeEmpty();
        services.Select(service => service.ServiceType).Where(IsHandler).Should().BeEquivalentTo(expected);
    }

    private static bool IsHandler(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() is var definition &&
        (definition == typeof(IRequestHandler<,>) || definition == typeof(IRequestHandler<>));
}
