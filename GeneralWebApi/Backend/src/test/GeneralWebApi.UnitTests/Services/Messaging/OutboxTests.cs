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

        var sent = Message with { OutboxId = 1 };
        _publisher.Verify(p => p.TryPublishLeaveDecisionAsync(sent, It.IsAny<CancellationToken>()), Times.Once);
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ContractReminder_IsPublishedOrSentDirectly(bool rabbitMq)
    {
        _publisher.Setup(p => p.TryPublishContractReminderAsync(It.IsAny<SendContractReminderEmailMessage>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _email.Setup(e => e.SendContractReminderEmailAsync("a@example.com", It.Is<ContractReminderEmailModel>(m =>
            m.Contracts.Single().EndDate == "1 Mar 2027"), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        Repository(_context).Enqueue(new SendContractReminderEmailMessage("a@example.com", "Anna", [new(7, "Marco", new(2027, 3, 1))], 1));
        await _context.SaveChangesAsync();
        await Dispatcher(rabbitMq).DispatchAsync();

        (await SavedAsync()).ProcessedAt.Should().NotBeNull();
        _publisher.Invocations.Should().HaveCount(rabbitMq ? 1 : 0);
        _email.Invocations.Should().HaveCount(rabbitMq ? 0 : 1);
    }

    [Fact]
    public async Task Consumer_SendFails_ThrowsSoTheMessageIsRetried()
    {
        await FluentActions.Awaiting(() => ConsumeAsync(1)).Should().ThrowAsync<InvalidOperationException>();
        MailServerAccepts();
        await ConsumeAsync(1); // the failed attempt does not block the next one
        _email.Invocations.Should().HaveCount(2);
    }

    [Fact]
    public async Task Consumer_RepeatedMessage_SendsOneEmail()
    {
        MailServerAccepts();
        await ConsumeAsync(1);
        await ConsumeAsync(1);
        _email.Invocations.Should().HaveCount(1);

        await ConsumeAsync(2); // the same content, but another decision
        _email.Invocations.Should().HaveCount(2);
    }

    [Fact]
    public async Task Consumer_WhileAnotherCopyIsSent_TriesAgainLater()
    {
        MailServerAccepts();
        await using var other = new ApplicationDbContext(_options);
        await Deliveries(other).TryClaimAsync("outbox:1"); // and never finishes: a crash
        await FluentActions.Awaiting(() => ConsumeAsync(1)).Should().ThrowAsync<InvalidOperationException>();
        _email.Invocations.Should().BeEmpty();

        (await _context.EmailDeliveries.SingleAsync()).SendingUntil = DateTime.UtcNow; // the reservation runs out
        await _context.SaveChangesAsync();
        await ConsumeAsync(1);
        _email.Invocations.Should().HaveCount(1);
    }

    [Fact]
    public async Task PasswordReset_SentDirectly_IsNotRepeatedByALateMessage()
    {
        _email.Setup(e => e.SendPasswordResetEmailAsync("a@example.com", "Anna", "token", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var message = new SendPasswordResetEmailMessage("a@example.com", "Anna", "token");
        await Deduplicator(_context).SendOnceAsync(SendPasswordResetEmailMessage.GetDeliveryKey("token"), () => Task.FromResult(true));

        await new SendPasswordResetEmailConsumer(_email.Object, Deduplicator(_context), Options.Create(new EmailSettings()))
            .Consume(Mock.Of<ConsumeContext<SendPasswordResetEmailMessage>>(c => c.Message == message));
        _email.Invocations.Should().BeEmpty();
        (await _context.EmailDeliveries.SingleAsync()).Key.Should().NotContain("token").And.StartWith("password-reset:");
    }

    private void MailServerAccepts() => _email.Setup(e => e.SendLeaveDecisionEmailAsync(
        It.IsAny<string>(), It.IsAny<LeaveDecisionEmailModel>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

    private async Task ConsumeAsync(int outboxId)
    {
        await using var context = new ApplicationDbContext(_options); // as for every message
        var message = Message with { OutboxId = outboxId };
        await new SendLeaveDecisionEmailConsumer(_email.Object, Deduplicator(context), Options.Create(new EmailSettings()))
            .Consume(Mock.Of<ConsumeContext<SendLeaveDecisionEmailMessage>>(c => c.Message == message));
    }

    private static EmailDeliveryRepository Deliveries(ApplicationDbContext context) => new(context, NullLogger<EmailDeliveryRepository>.Instance);

    private static EmailDeduplicator Deduplicator(ApplicationDbContext context) => new(Deliveries(context), NullLogger<EmailDeduplicator>.Instance);

    [Fact]
    public void Templates_ContainTheDecision()
    {
        var templates = new RazorTemplateService();
        var model = Message.ToLeaveDecision();
        templates.RenderHtmlTemplate("LeaveDecisionEmail", model).Should().Contain("1 Mar 2027").And.Contain("Too &lt;busy&gt;");
        templates.RenderTextTemplate("LeaveDecisionEmailText", model).Should().Contain("Hello Anna D'Amico,").And.Contain("Reason: Too <busy>");
        templates.RenderTextTemplate("LeaveDecisionEmailText", (Message with { Reason = null }).ToLeaveDecision()).Should().NotContain("Reason");
        templates.RenderTextTemplate("LeaveDecisionEmailText", (Message with { EndDate = Message.StartDate, DayPart = "Morning", WorkingDays = 0.5m }).ToLeaveDecision())
            .Should().Contain("1 Mar 2027, morning (working days: 0.5)");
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
        Repository(_context), _publisher.Object, _email.Object, Deduplicator(_context),
        Options.Create(new RabbitMqSettings { Enabled = rabbitMq }),
        Options.Create(new EmailSettings { Enabled = emailEnabled }),
        NullLogger<OutboxDispatcher>.Instance);
}
