using System.Text.Json;
using GeneralWebApi.Domain.Entities.Messaging;
using GeneralWebApi.Email.Configuration;
using GeneralWebApi.Email.Services;
using GeneralWebApi.Integration.Repository.OutboxRepository;
using GeneralWebApi.Messaging.Configuration;
using GeneralWebApi.Messaging.Contracts;
using GeneralWebApi.Messaging.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GeneralWebApi.Application.Services.Outbox;

/// <summary>
/// Hands the messages of the outbox to RabbitMQ, or sends the email itself when RabbitMQ is disabled.
/// A message that fails stays in the table and is tried again.
/// </summary>
public class OutboxDispatcher : IOutboxDispatcher
{
    private const int BatchSize = 20;

    private readonly IOutboxRepository _outboxRepository;
    private readonly IEmailMessagePublisher _publisher;
    private readonly IEmailService _emailService;
    private readonly IEmailDeduplicator _deduplicator;
    private readonly RabbitMqSettings _rabbitMqSettings;
    private readonly EmailSettings _emailSettings;
    private readonly ILogger<OutboxDispatcher> _logger;

    public OutboxDispatcher(
        IOutboxRepository outboxRepository,
        IEmailMessagePublisher publisher,
        IEmailService emailService,
        IEmailDeduplicator deduplicator,
        IOptions<RabbitMqSettings> rabbitMqSettings,
        IOptions<EmailSettings> emailSettings,
        ILogger<OutboxDispatcher> logger)
    {
        _outboxRepository = outboxRepository;
        _publisher = publisher;
        _emailService = emailService;
        _deduplicator = deduplicator;
        _rabbitMqSettings = rabbitMqSettings.Value;
        _emailSettings = emailSettings.Value;
        _logger = logger;
    }

    public async Task DispatchAsync(CancellationToken cancellationToken = default)
    {
        foreach (var message in await _outboxRepository.GetDueAsync(BatchSize, cancellationToken))
        {
            if (!await _outboxRepository.TryClaimAsync(message, cancellationToken))
                continue;

            if (!await SendAsync(message, cancellationToken))
            {
                // The others would probably fail for the same reason: they are tried on the next run
                _logger.LogWarning("Outbox message {Id} ({Type}) was not sent, attempt {Attempts}. It will be tried again", message.Id, message.Type, message.Attempts);
                return;
            }
            await _outboxRepository.CompleteAsync(message, cancellationToken);
        }
    }

    private async Task<bool> SendAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        switch (message.Type)
        {
            case nameof(SendLeaveDecisionEmailMessage):
                var email = JsonSerializer.Deserialize<SendLeaveDecisionEmailMessage>(message.Payload)! with { OutboxId = message.Id };
                if (_rabbitMqSettings.Enabled)
                    return await _publisher.TryPublishLeaveDecisionAsync(email, cancellationToken);
                if (!_emailSettings.Enabled)
                    return true; // Nothing to send
                return await _deduplicator.SendOnceAsync(email.DeliveryKey,
                    () => _emailService.SendLeaveDecisionEmailAsync(email.ToEmail, email.ToLeaveDecision(), cancellationToken),
                    cancellationToken);
            case nameof(SendContractReminderEmailMessage):
                var reminder = JsonSerializer.Deserialize<SendContractReminderEmailMessage>(message.Payload)! with { OutboxId = message.Id };
                if (_rabbitMqSettings.Enabled)
                    return await _publisher.TryPublishContractReminderAsync(reminder, cancellationToken);
                if (!_emailSettings.Enabled)
                    return true; // Nothing to send
                return await _deduplicator.SendOnceAsync(reminder.DeliveryKey,
                    () => _emailService.SendContractReminderEmailAsync(reminder.ToEmail, reminder.ToContractReminder(), cancellationToken),
                    cancellationToken);
            default:
                _logger.LogError("Unknown outbox message type {Type}", message.Type);
                return false;
        }
    }
}
