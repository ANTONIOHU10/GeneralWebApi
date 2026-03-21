namespace GeneralWebApi.Messaging.Contracts;

/// <summary>
/// Command to send a password reset email via the SMTP worker (consumed from RabbitMQ).
/// </summary>
public record SendPasswordResetEmailMessage(string ToEmail, string ToName, string ResetToken);
