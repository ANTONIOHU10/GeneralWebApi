using GeneralWebApi.Logging.Services;
using GeneralWebApi.Messaging.Contracts;
using MassTransit;

namespace GeneralWebApi.Messaging.Services;

public class EmailMessagePublisher : IEmailMessagePublisher
{
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ILoggingService? _logger;

    public EmailMessagePublisher(IPublishEndpoint publishEndpoint, ILoggingService? logger = null)
    {
        _publishEndpoint = publishEndpoint;
        _logger = logger;
    }

    public async Task<bool> TryPublishPasswordResetAsync(
        string toEmail,
        string toName,
        string resetToken,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _publishEndpoint.Publish(
                new SendPasswordResetEmailMessage(toEmail, toName, resetToken),
                cancellationToken);
            return true;
        }
        catch (Exception ex)
        {
            _logger?.LogError("Failed to publish password reset email for {Email}: {Error}", toEmail, ex.Message);
            return false;
        }
    }
}
