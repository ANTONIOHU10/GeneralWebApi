using FluentAssertions;
using GeneralWebApi.Application.Services.Outbox;
using GeneralWebApi.Domain.Entities.Messaging;
using GeneralWebApi.Email.Configuration;
using GeneralWebApi.Email.Models;
using GeneralWebApi.Email.Services;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.OutboxRepository;
using GeneralWebApi.Messaging.Configuration;
using GeneralWebApi.Messaging.Consumers;
using GeneralWebApi.Messaging.Contracts;
using GeneralWebApi.Messaging.Services;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace GeneralWebApi.UnitTests.Services.Messaging;

public sealed class OutboxTests : IDisposable
{
    private static readonly SendLeaveDecisionEmailMessage Message =
        new("a@example.com", "Anna D'Amico", "Rejected", new(2027, 3, 1), new(2027, 3, 5), 5, "Too <busy>");

    private readonly DbContextOptions<ApplicationDbContext> _options = new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
    private readonly ApplicationDbContext _context;
    private readonly Mock<IEmailMessagePublisher> _publisher = new();
    private readonly Mock<IEmailService> _email = new();

    public OutboxTests()
    {
        _context = new ApplicationDbContext(_options);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Sent_IsPublishedOnce_AndItsContentRemoved()
    {
        Accept(true);
        await EnqueueAsync();
        await Dispatcher().DispatchAsync();
        await Dispatcher().DispatchAsync();

        _publisher.Verify(p => p.TryPublishLeaveDecisionAsync(Message, It.IsAny<CancellationToken>()), Times.Once);
        var saved = await SavedAsync();
        saved.ProcessedAt.Should().NotBeNull();
        saved.Payload.Should().BeEmpty();
        _email.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task BrokerDown_KeepsTheMessage_AndTriesAgainLater()
    {
        Accept(false);
        await EnqueueAsync();
        await EnqueueAsync();
        await Dispatcher().DispatchAsync(); // the second one is not even tried
        await _context.OutboxMessages.ForEachAsync(m => m.Attempts.Should().Be(m.Id == 1 ? 1 : 0));

        await Dispatcher().DispatchAsync(); // a minute has not passed for the first one
        _publisher.Verify(p => p.TryPublishLeaveDecisionAsync(It.IsAny<SendLeaveDecisionEmailMessage>(), It.IsAny<CancellationToken>()), Times.Exactly(2));

        Accept(true);
        await _context.OutboxMessages.ForEachAsync(m => m.NextAttemptAt = DateTime.UtcNow);
        await _context.SaveChangesAsync();
        await Dispatcher().DispatchAsync();
        (await _context.OutboxMessages.CountAsync(m => m.ProcessedAt == null)).Should().Be(0);
    }

    [Fact]
    public async Task OldMessage_IsNotSent()
    {
        await EnqueueAsync();
        (await _context.OutboxMessages.SingleAsync()).CreatedAt = DateTime.UtcNow.AddDays(-8);
        await _context.SaveChangesAsync();
        await Dispatcher().DispatchAsync();
        _publisher.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task TwoServers_OnlyOneGetsTheMessage()
    {
        await EnqueueAsync();
        await using var other = new ApplicationDbContext(_options);
        var (first, second) = (Repository(_context), Repository(other));
        var (mine, theirs) = ((await first.GetDueAsync(1)).Single(), (await second.GetDueAsync(1)).Single());

        (await first.TryClaimAsync(mine)).Should().BeTrue();
        (await second.TryClaimAsync(theirs)).Should().BeFalse();
        await other.SaveChangesAsync(); // still usable
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WithoutRabbitMq_TheEmailIsSentDirectly_IfEnabled(bool emailEnabled)
    {
        _email.Setup(e => e.SendLeaveDecisionEmailAsync("a@example.com", It.Is<LeaveDecisionEmailModel>(m =>
            m.Decision == "rejected" && m.Period == "1 Mar 2027 – 5 Mar 2027"), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        await EnqueueAsync();
        await Dispatcher(rabbitMq: false, emailEnabled).DispatchAsync();

        (await SavedAsync()).ProcessedAt.Should().NotBeNull();
        _email.Invocations.Should().HaveCount(emailEnabled ? 1 : 0);
        _publisher.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Consumer_SendFails_ThrowsSoTheMessageIsRetried()
    {
        var context = Mock.Of<ConsumeContext<SendLeaveDecisionEmailMessage>>(c => c.Message == Message);
        await new SendLeaveDecisionEmailConsumer(_email.Object, Options.Create(new EmailSettings()))
            .Invoking(c => c.Consume(context)).Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public void Templates_ContainTheDecision()
    {
        var templates = new RazorTemplateService();
        var model = Message.ToLeaveDecision();
        templates.RenderHtmlTemplate("LeaveDecisionEmail", model).Should().Contain("1 Mar 2027").And.Contain("Too &lt;busy&gt;");
        templates.RenderTextTemplate("LeaveDecisionEmailText", model).Should().Contain("Hello Anna D'Amico,").And.Contain("Reason: Too <busy>");
        templates.RenderTextTemplate("LeaveDecisionEmailText", (Message with { Reason = null }).ToLeaveDecision()).Should().NotContain("Reason");
        templates.RenderHtmlTemplate("PasswordResetEmail", new PasswordResetEmailModel { ResetLink = "https://x.it/a" }).Should().Contain("https://x.it/a");
    }

    private void Accept(bool accepted) => _publisher
        .Setup(p => p.TryPublishLeaveDecisionAsync(It.IsAny<SendLeaveDecisionEmailMessage>(), It.IsAny<CancellationToken>())).ReturnsAsync(accepted);

    private async Task EnqueueAsync()
    {
        Repository(_context).Enqueue(Message);
        await _context.SaveChangesAsync();
    }

    private Task<OutboxMessage> SavedAsync() => _context.OutboxMessages.AsNoTracking().SingleAsync();

    private static OutboxRepository Repository(ApplicationDbContext context) => new(context, NullLogger<OutboxRepository>.Instance);

    private OutboxDispatcher Dispatcher(bool rabbitMq = true, bool emailEnabled = true) => new(
        Repository(_context), _publisher.Object, _email.Object,
        Options.Create(new RabbitMqSettings { Enabled = rabbitMq }),
        Options.Create(new EmailSettings { Enabled = emailEnabled }),
        NullLogger<OutboxDispatcher>.Instance);
}
