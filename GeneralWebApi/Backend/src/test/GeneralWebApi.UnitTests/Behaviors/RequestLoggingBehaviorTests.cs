using FluentAssertions;
using GeneralWebApi.Application.Behaviors;
using GeneralWebApi.Application.Extensions;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.UnitTests.Behaviors;

public class RequestLoggingBehaviorTests
{
    private sealed record Login(string Password) : IRequest<string>;

    private readonly ListLogger _logger = new();

    private Task<string> Run(RequestHandlerDelegate<string> handler, CancellationToken cancellationToken = default) =>
        new RequestLoggingBehavior<Login, string>(_logger).Handle(new Login("secret"), handler, cancellationToken);

    [Fact]
    public async Task Success_IsLoggedAsDebugWithoutTheContent()
    {
        (await Run(_ => Task.FromResult("ok"))).Should().Be("ok");

        var (level, message) = _logger.Entries.Should().ContainSingle().Subject;
        level.Should().Be(LogLevel.Debug);
        message.Should().MatchRegex(@"^Login completed in \d+ ms$");
    }

    [Fact]
    public async Task SlowRequest_IsAWarning()
    {
        await Run(async _ => { await Task.Delay(1100); return "ok"; });

        var (level, message) = _logger.Entries.Should().ContainSingle().Subject;
        level.Should().Be(LogLevel.Warning);
        message.Should().StartWith("Login is slow:");
    }

    [Fact]
    public async Task Failure_IsLoggedAndPassedOn()
    {
        var act = () => Run(_ => throw new KeyNotFoundException("secret"));

        await act.Should().ThrowAsync<KeyNotFoundException>();
        var (level, message) = _logger.Entries.Should().ContainSingle().Subject;
        level.Should().Be(LogLevel.Warning);
        message.Should().Contain("KeyNotFoundException").And.NotContain("secret");
    }

    [Fact]
    public async Task CancelledRequest_IsNotAFailure()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        var act = () => Run(token => Task.FromCanceled<string>(token), source.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        _logger.Entries.Should().ContainSingle().Which.Level.Should().Be(LogLevel.Debug);
    }

    [Fact]
    public void Behavior_IsRegisteredForEveryRequest()
    {
        var services = new ServiceCollection();
        services.AddCSVExport();

        services.Should().ContainSingle(service => service.ServiceType == typeof(IPipelineBehavior<,>))
            .Which.ImplementationType.Should().Be(typeof(RequestLoggingBehavior<,>));
    }

    private sealed class ListLogger : ILogger<RequestLoggingBehavior<Login, string>>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
