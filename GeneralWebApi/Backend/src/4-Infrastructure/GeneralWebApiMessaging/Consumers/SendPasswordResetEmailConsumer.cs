using GeneralWebApi.Email.Services;
using GeneralWebApi.Logging.Services;
using GeneralWebApi.Messaging.Contracts;
using MassTransit;

namespace GeneralWebApi.Messaging.Consumers;

/// <summary>
/// Consumes password-reset email commands and sends mail via <see cref="IEmailService"/>.
/// </summary>
public class SendPasswordResetEmailConsumer : IConsumer<SendPasswordResetEmailMessage>
{
    private readonly IEmailService _emailService;
    private readonly ILoggingService? _logger;

    public SendPasswordResetEmailConsumer(IEmailService emailService, ILoggingService? logger = null)
    {
        _emailService = emailService;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<SendPasswordResetEmailMessage> context)
    {
        var m = context.Message;
        var ok = await _emailService.SendPasswordResetEmailAsync(m.ToEmail, m.ToName, m.ResetToken, context.CancellationToken);
        if (!ok)
        {
            _logger?.LogWarning("Consumer could not send password reset email to {Email}", m.ToEmail);
        }
    }
}
