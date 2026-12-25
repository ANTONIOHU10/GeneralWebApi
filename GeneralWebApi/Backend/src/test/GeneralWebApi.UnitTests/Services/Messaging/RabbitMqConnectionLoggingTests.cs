using FluentAssertions;
using GeneralWebApi.Logging.Services;
using GeneralWebApi.Messaging.Configuration;
using GeneralWebApi.Messaging.Health;
using GeneralWebApi.Messaging.Services;
using MassTransit;
using Microsoft.Extensions.Options;
using Moq;
using RabbitMQ.Client.Exceptions;
using Xunit;

namespace GeneralWebApi.UnitTests.Services.Messaging;

public class RabbitMqConnectionLoggingTests
{
    private readonly RabbitMqSettings _settings = new();
    private readonly Mock<ILoggingService> _logger = new();

    [Fact]
    public async Task Observer_LogsOncePerStateChange()
    {
        var observer = new RabbitMqConnectionObserver(Options.Create(_settings), _logger.Object);
        var faulted = Mock.Of<ReceiveEndpointFaulted>(f =>
            f.Exception == new BrokerUnreachableException(new Exception("refused")));
        var ready = Mock.Of<ReceiveEndpointReady>();

        await observer.Faulted(faulted);
        await observer.Faulted(faulted);
        await observer.Ready(ready);
        await observer.Ready(ready);
        await observer.Faulted(faulted);

        _logger.Verify(l => l.LogWarning(It.IsAny<string>(), It.IsAny<object[]>()), Times.Exactly(2));
        _logger.Verify(l => l.LogInformation(It.IsAny<string>(), It.IsAny<object[]>()), Times.Once);
    }

    [Fact]
    public void Describe_BrokerDown_NamesTheAddress()
    {
        var exception = new Exception("outer", new BrokerUnreachableException(new Exception("refused")));

        RabbitMqConnectionError.Describe(exception, _settings)
            .Should().StartWith("Cannot connect to RabbitMQ at localhost:5672.");
    }

    [Fact]
    public void Describe_WrongCredentials_PointsToTheLogin()
    {
        var exception = new BrokerUnreachableException(
            new AggregateException(new AuthenticationFailureException("ACCESS_REFUSED")));

        RabbitMqConnectionError.Describe(exception, _settings)
            .Should().Contain("rejected the login for user 'guest'");
    }
}
