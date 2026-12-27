using FluentAssertions;
using GeneralWebApi.Email.Configuration;
using GeneralWebApi.Email.Services;
using GeneralWebApi.Messaging.Consumers;
using GeneralWebApi.Messaging.Contracts;
using GeneralWebApi.Messaging.Services;
using MassTransit;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace GeneralWebApi.UnitTests.Services.Messaging;

public class PasswordResetEmailDeliveryTests
{
    private readonly Mock<IEmailService> _email = new();
    private readonly ConsumeContext<SendPasswordResetEmailMessage> _context =
        Mock.Of<ConsumeContext<SendPasswordResetEmailMessage>>(c =>
            c.Message == new SendPasswordResetEmailMessage("a@example.com", "alice", "token"));

    private SendPasswordResetEmailConsumer Consumer(bool enabled) =>
        new(_email.Object, new SendAlways(), Options.Create(new EmailSettings { Enabled = enabled }));

    [Fact]
    public async Task Consumer_SendFails_ThrowsSoTheMessageIsRetried()
    {
        await Consumer(enabled: true).Invoking(c => c.Consume(_context))
            .Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Consumer_EmailDisabled_DoesNotRetry()
    {
        await Consumer(enabled: false).Invoking(c => c.Consume(_context)).Should().NotThrowAsync();
        _email.VerifyNoOtherCalls();
    }

    private sealed class SendAlways : IEmailDeduplicator
    {
        public Task<bool> SendOnceAsync(string key, Func<Task<bool>> send, CancellationToken cancellationToken = default) => send();
    }

    [Fact]
    public async Task Publisher_BrokerDown_GivesUpSoTheCallerCanFallBack()
    {
        // MassTransit waits for the connection until the token is cancelled
        var endpoint = new Mock<IPublishEndpoint>();
        endpoint.Setup(e => e.Publish(It.IsAny<SendPasswordResetEmailMessage>(), It.IsAny<CancellationToken>()))
            .Returns((SendPasswordResetEmailMessage _, CancellationToken ct) => Task.Delay(Timeout.Infinite, ct));

        var published = await new EmailMessagePublisher(endpoint.Object)
            .TryPublishPasswordResetAsync("a@example.com", "alice", "token")
            .WaitAsync(TimeSpan.FromSeconds(15));

        published.Should().BeFalse();
    }
}
