using GeneralWebApi.Email.Configuration;
using GeneralWebApi.Email.Services;
using GeneralWebApi.Logging.Services;
using GeneralWebApi.Messaging.Contracts;
using GeneralWebApi.Messaging.Services;
using MassTransit;
using Microsoft.Extensions.Options;

namespace GeneralWebApi.Messaging.Consumers;

/// <summary>
/// Sends the email about a leave decision via <see cref="IEmailService"/>.
/// </summary>
public class SendLeaveDecisionEmailConsumer : IConsumer<SendLeaveDecisionEmailMessage>
{
    private readonly IEmailService _emailService;
    private readonly IEmailDeduplicator _deduplicator;
    private readonly EmailSettings _emailSettings;
    private readonly ILoggingService? _logger;

    public SendLeaveDecisionEmailConsumer(IEmailService emailService, IEmailDeduplicator deduplicator, IOptions<EmailSettings> emailSettings, ILoggingService? logger = null)
    {
        _emailService = emailService;
        _deduplicator = deduplicator;
        _emailSettings = emailSettings.Value;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<SendLeaveDecisionEmailMessage> context)
    {
        var m = context.Message;
        if (!_emailSettings.Enabled)
        {
            _logger?.LogInformation("Email service is disabled. Skipping leave email to {Email}", m.ToEmail);
            return;
        }

        if (!await _deduplicator.SendOnceAsync(m.DeliveryKey,
                () => _emailService.SendLeaveDecisionEmailAsync(m.ToEmail, m.ToLeaveDecision(), context.CancellationToken),
                context.CancellationToken))
        {
            // Returning normally would acknowledge the message and lose the email: fail so it is retried
            throw new InvalidOperationException($"Could not send the leave email to {m.ToEmail}");
        }
    }
}
