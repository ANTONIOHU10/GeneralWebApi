using GeneralWebApi.Messaging.Contracts;

namespace GeneralWebApi.Messaging.Services;

/// <summary>
/// Publishes email-related commands to RabbitMQ (MassTransit). When messaging is disabled, a no-op implementation is used.
/// </summary>
public interface IEmailMessagePublisher
{
    /// <summary>
    /// Publishes a password-reset email command. Returns true if the message was accepted for delivery; false if publishing was skipped or failed (caller may fall back to <see cref="GeneralWebApi.Email.Services.IEmailService"/>).
    /// </summary>
    Task<bool> TryPublishPasswordResetAsync(
        string toEmail,
        string toName,
        string resetToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Publishes an email about a leave decision. False if it was not accepted: the outbox keeps it and tries again.
    /// </summary>
    Task<bool> TryPublishLeaveDecisionAsync(SendLeaveDecisionEmailMessage message, CancellationToken cancellationToken = default);

    /// <summary>
    /// Publishes a reminder of contracts to renew. False if it was not accepted: the outbox keeps it and tries again.
    /// </summary>
    Task<bool> TryPublishContractReminderAsync(SendContractReminderEmailMessage message, CancellationToken cancellationToken = default);
}
