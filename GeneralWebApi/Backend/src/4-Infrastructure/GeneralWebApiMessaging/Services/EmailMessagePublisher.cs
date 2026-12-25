using GeneralWebApi.Logging.Services;
using GeneralWebApi.Messaging.Contracts;
using MassTransit;

namespace GeneralWebApi.Messaging.Services;

public class EmailMessagePublisher : IEmailMessagePublisher
{
    // MassTransit waits for the broker instead of failing, so give up and let the caller send directly
    private static readonly TimeSpan PublishTimeout = TimeSpan.FromSeconds(5);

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
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(PublishTimeout);

        try
        {
            await _publishEndpoint.Publish(
                new SendPasswordResetEmailMessage(toEmail, toName, resetToken),
                timeout.Token);
            return true;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger?.LogWarning("RabbitMQ did not accept the password reset email for {Email} within {Seconds} s", toEmail, PublishTimeout.TotalSeconds);
            return false;
        }
        catch (Exception ex)
        {
            _logger?.LogError("Failed to publish password reset email for {Email}: {Error}", toEmail, ex.Message);
            return false;
        }
    }
}
