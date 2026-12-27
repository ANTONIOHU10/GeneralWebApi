using GeneralWebApi.Email.Configuration;
using GeneralWebApi.Email.Services;
using GeneralWebApi.Logging.Services;
using GeneralWebApi.Messaging.Contracts;
using GeneralWebApi.Messaging.Services;
using MassTransit;
using Microsoft.Extensions.Options;

namespace GeneralWebApi.Messaging.Consumers;

/// <summary>
/// Consumes password-reset email commands and sends mail via <see cref="IEmailService"/>.
/// </summary>
public class SendPasswordResetEmailConsumer : IConsumer<SendPasswordResetEmailMessage>
{
    private readonly IEmailService _emailService;
    private readonly IEmailDeduplicator _deduplicator;
    private readonly EmailSettings _emailSettings;
    private readonly ILoggingService? _logger;

    public SendPasswordResetEmailConsumer(IEmailService emailService, IEmailDeduplicator deduplicator, IOptions<EmailSettings> emailSettings, ILoggingService? logger = null)
    {
        _emailService = emailService;
        _deduplicator = deduplicator;
        _emailSettings = emailSettings.Value;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<SendPasswordResetEmailMessage> context)
    {
        var m = context.Message;
        if (!_emailSettings.Enabled)
        {
            _logger?.LogInformation("Email service is disabled. Skipping password reset email to {Email}", m.ToEmail);
            return;
        }

        var ok = await _deduplicator.SendOnceAsync(m.DeliveryKey,
            () => _emailService.SendPasswordResetEmailAsync(m.ToEmail, m.ToName, m.ResetToken, context.CancellationToken),
            context.CancellationToken);
        if (!ok)
        {
            // Returning normally would acknowledge the message and lose the email: fail so it is retried
            throw new InvalidOperationException($"Could not send the password reset email to {m.ToEmail}");
        }
    }
}
