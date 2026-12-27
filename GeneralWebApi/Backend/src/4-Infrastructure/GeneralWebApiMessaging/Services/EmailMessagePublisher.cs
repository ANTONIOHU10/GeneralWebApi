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

    public Task<bool> TryPublishPasswordResetAsync(
        string toEmail,
        string toName,
        string resetToken,
        CancellationToken cancellationToken = default) =>
        TryPublishAsync(new SendPasswordResetEmailMessage(toEmail, toName, resetToken), toEmail, cancellationToken);

    public Task<bool> TryPublishLeaveDecisionAsync(SendLeaveDecisionEmailMessage message, CancellationToken cancellationToken = default) =>
        TryPublishAsync(message, message.ToEmail, cancellationToken);

    public Task<bool> TryPublishContractReminderAsync(SendContractReminderEmailMessage message, CancellationToken cancellationToken = default) =>
        TryPublishAsync(message, message.ToEmail, cancellationToken);

    private async Task<bool> TryPublishAsync<T>(T message, string toEmail, CancellationToken cancellationToken) where T : class
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(PublishTimeout);

        try
        {
            await _publishEndpoint.Publish(message, timeout.Token);
            return true;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger?.LogWarning("RabbitMQ did not accept {Message} for {Email} within {Seconds} s", typeof(T).Name, toEmail, PublishTimeout.TotalSeconds);
            return false;
        }
        catch (Exception ex)
        {
            _logger?.LogError("Failed to publish {Message} for {Email}: {Error}", typeof(T).Name, toEmail, ex.Message);
            return false;
        }
    }
}
