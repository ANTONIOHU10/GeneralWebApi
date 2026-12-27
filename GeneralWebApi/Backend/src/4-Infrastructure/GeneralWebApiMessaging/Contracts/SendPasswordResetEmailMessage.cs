using System.Security.Cryptography;
using System.Text;

namespace GeneralWebApi.Messaging.Contracts;

/// <summary>
/// Command to send a password reset email via the SMTP worker (consumed from RabbitMQ).
/// </summary>
public record SendPasswordResetEmailMessage(string ToEmail, string ToName, string ResetToken)
{
    /// <summary>
    /// Every request has its own token. Only its hash is stored, as in PasswordResetTokens.
    /// </summary>
    public string DeliveryKey => GetDeliveryKey(ResetToken);

    public static string GetDeliveryKey(string resetToken) =>
        $"password-reset:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(resetToken)))}";
}
