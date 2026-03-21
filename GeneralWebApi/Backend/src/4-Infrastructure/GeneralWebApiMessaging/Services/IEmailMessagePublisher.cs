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
}
