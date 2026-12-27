using GeneralWebApi.Email.Configuration;
using GeneralWebApi.Email.Models;
using GeneralWebApi.Logging.Services;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace GeneralWebApi.Email.Services;

/// <summary>
/// Email service implementation using MailKit
/// </summary>
public class EmailService : IEmailService
{
    private readonly EmailSettings _settings;
    private readonly ILoggingService? _logger;
    private readonly RazorTemplateService _templateService;

    public EmailService(
        IOptions<EmailSettings> settings,
        RazorTemplateService templateService,
        ILoggingService? logger = null)
    {
        _settings = settings.Value;
        _templateService = templateService;
        _logger = logger;
    }

    /// <summary>
    /// Send password reset email
    /// </summary>
    public async Task<bool> SendPasswordResetEmailAsync(
        string toEmail,
        string toName,
        string resetToken,
        CancellationToken cancellationToken = default)
    {
        if (!_settings.Enabled)
        {
            _logger?.LogInformation("Email service is disabled. Skipping email send to: {Email}", toEmail);
            return false;
        }

        // Create reset link
        var resetLink = $"{_settings.FrontendBaseUrl.TrimEnd('/')}/reset-password?token={Uri.EscapeDataString(resetToken)}";

        return await SendAsync(toEmail, toName, "Password Reset Request", "PasswordResetEmail", new PasswordResetEmailModel
        {
            RecipientName = toName,
            ResetLink = resetLink,
            CompanyName = _settings.FromName,
            ExpirationMinutes = 30
        }, cancellationToken);
    }

    /// <summary>
    /// Tell an employee that leave was approved, rejected or cancelled
    /// </summary>
    public async Task<bool> SendLeaveDecisionEmailAsync(string toEmail, LeaveDecisionEmailModel model, CancellationToken cancellationToken = default)
    {
        if (!_settings.Enabled)
        {
            _logger?.LogInformation("Email service is disabled. Skipping email send to: {Email}", toEmail);
            return false;
        }

        model.LeaveLink = $"{_settings.FrontendBaseUrl.TrimEnd('/')}/private/leave";
        model.CompanyName = _settings.FromName;
        return await SendAsync(toEmail, model.RecipientName, $"Leave {model.Decision}: {model.Period}", "LeaveDecisionEmail", model, cancellationToken);
    }

    /// <summary>
    /// Remind somebody of contracts to renew
    /// </summary>
    public async Task<bool> SendContractReminderEmailAsync(string toEmail, ContractReminderEmailModel model, CancellationToken cancellationToken = default)
    {
        if (!_settings.Enabled)
        {
            _logger?.LogInformation("Email service is disabled. Skipping email send to: {Email}", toEmail);
            return false;
        }

        model.ContractsLink = $"{_settings.FrontendBaseUrl.TrimEnd('/')}/private/contract-reminders";
        model.CompanyName = _settings.FromName;
        return await SendAsync(toEmail, model.RecipientName, $"Contracts to renew: {model.Contracts.Count + model.MoreCount}", "ContractReminderEmail", model, cancellationToken);
    }

    /// <summary>
    /// Fill the HTML and the text template, whose name ends with "Text", and send them
    /// </summary>
    private async Task<bool> SendAsync<T>(string toEmail, string toName, string subject, string template, T model, CancellationToken cancellationToken)
    {
        try
        {
            // Create email message
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(_settings.FromName, _settings.FromEmail));
            message.To.Add(new MailboxAddress(toName, toEmail));
            message.Subject = subject;

            // Generate email body using Razor templates
            var bodyBuilder = new BodyBuilder
            {
                HtmlBody = _templateService.RenderHtmlTemplate(template, model),
                TextBody = _templateService.RenderTextTemplate($"{template}Text", model)
            };

            message.Body = bodyBuilder.ToMessageBody();

            // Send email using SMTP
            using var client = new SmtpClient();
            await client.ConnectAsync(_settings.SmtpHost, _settings.SmtpPort, _settings.EnableSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.None, cancellationToken);

            if (!string.IsNullOrEmpty(_settings.SmtpUsername) && !string.IsNullOrEmpty(_settings.SmtpPassword))
            {
                await client.AuthenticateAsync(_settings.SmtpUsername, _settings.SmtpPassword, cancellationToken);
            }

            await client.SendAsync(message, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);

            _logger?.LogInformation("{Template} sent successfully to: {Email}", template, toEmail);
            return true;
        }
        catch (Exception ex)
        {
            _logger?.LogError("Failed to send {Template} to {Email}: {Error}", template, toEmail, ex.Message);
            return false;
        }
    }
}

