using GeneralWebApi.Email.Models;

namespace GeneralWebApi.Email.Services;

/// <summary>
/// Email service interface for sending emails
/// </summary>
public interface IEmailService
{
    /// <summary>
    /// Send password reset email
    /// </summary>
    /// <param name="toEmail">Recipient email address</param>
    /// <param name="toName">Recipient name</param>
    /// <param name="resetToken">Password reset token</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>True if email was sent successfully, false otherwise</returns>
    Task<bool> SendPasswordResetEmailAsync(
        string toEmail,
        string toName,
        string resetToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Tell an employee that leave was approved, rejected or cancelled
    /// </summary>
    /// <returns>True if email was sent successfully, false otherwise</returns>
    Task<bool> SendLeaveDecisionEmailAsync(string toEmail, LeaveDecisionEmailModel model, CancellationToken cancellationToken = default);

    /// <summary>
    /// Remind somebody of contracts to renew
    /// </summary>
    /// <returns>True if email was sent successfully, false otherwise</returns>
    Task<bool> SendContractReminderEmailAsync(string toEmail, ContractReminderEmailModel model, CancellationToken cancellationToken = default);
}

