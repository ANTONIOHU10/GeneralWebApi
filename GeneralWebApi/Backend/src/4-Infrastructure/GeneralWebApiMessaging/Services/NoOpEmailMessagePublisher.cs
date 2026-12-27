using GeneralWebApi.Messaging.Contracts;

namespace GeneralWebApi.Messaging.Services;

/// <summary>
/// Used when RabbitMQ is disabled in configuration so the API can start without a broker.
/// </summary>
public sealed class NoOpEmailMessagePublisher : IEmailMessagePublisher
{
    public Task<bool> TryPublishPasswordResetAsync(
        string toEmail,
        string toName,
        string resetToken,
        CancellationToken cancellationToken = default)
        => Task.FromResult(false);

    public Task<bool> TryPublishLeaveDecisionAsync(SendLeaveDecisionEmailMessage message, CancellationToken cancellationToken = default)
        => Task.FromResult(false);

    public Task<bool> TryPublishContractReminderAsync(SendContractReminderEmailMessage message, CancellationToken cancellationToken = default)
        => Task.FromResult(false);
}
