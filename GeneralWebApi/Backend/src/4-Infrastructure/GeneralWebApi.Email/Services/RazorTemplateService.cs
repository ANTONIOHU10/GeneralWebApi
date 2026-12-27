using GeneralWebApi.Email.Models;
using GeneralWebApi.Logging.Services;
using RazorEngine;
using RazorEngine.Templating;
using System.Reflection;

namespace GeneralWebApi.Email.Services;

/// <summary>
/// Service for rendering Razor email templates
/// </summary>
public class RazorTemplateService
{
    private readonly ILoggingService? _logger;
    private static readonly object _lockObject = new object();
    private static bool _templatesLoaded = false;

    public RazorTemplateService(ILoggingService? logger = null)
    {
        _logger = logger;
        LoadTemplates();
    }

    /// <summary>
    /// Load email templates from embedded resources
    /// </summary>
    private void LoadTemplates()
    {
        if (_templatesLoaded) return;

        lock (_lockObject)
        {
            if (_templatesLoaded) return;

            try
            {
                Load("PasswordResetEmail", typeof(PasswordResetEmailModel));
                Load("PasswordResetEmailText", typeof(PasswordResetEmailModel));
                Load("LeaveDecisionEmail", typeof(LeaveDecisionEmailModel));
                Load("LeaveDecisionEmailText", typeof(LeaveDecisionEmailModel));
                Load("ContractReminderEmail", typeof(ContractReminderEmailModel));
                Load("ContractReminderEmailText", typeof(ContractReminderEmailModel));

                _templatesLoaded = true;
                _logger?.LogInformation("Email templates loaded successfully");
            }
            catch (Exception ex)
            {
                _logger?.LogError("Failed to load email templates: {Error}", ex.Message);
                throw;
            }
        }
    }

    private void Load(string name, Type modelType)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"GeneralWebApi.Email.Templates.{name}.cshtml");
        if (stream == null)
        {
            _logger?.LogWarning("{Template} template not found as embedded resource", name);
            return;
        }

        using var reader = new StreamReader(stream);
        Engine.Razor.Compile(reader.ReadToEnd(), name, modelType);
        _logger?.LogInformation("{Template} template loaded", name);
    }

    /// <summary>
    /// Render HTML email template
    /// </summary>
    /// <param name="templateName">Template name</param>
    /// <param name="model">Template model</param>
    /// <returns>Rendered HTML string</returns>
    public string RenderHtmlTemplate<T>(string templateName, T model)
    {
        try
        {
            return Engine.Razor.Run(templateName, typeof(T), model);
        }
        catch (Exception ex)
        {
            _logger?.LogError("Failed to render HTML template {TemplateName}: {Error}", templateName, ex.Message);
            throw;
        }
    }

    /// <summary>
    /// Render text email template
    /// </summary>
    /// <param name="templateName">Template name</param>
    /// <param name="model">Template model</param>
    /// <returns>Rendered text string</returns>
    public string RenderTextTemplate<T>(string templateName, T model)
    {
        try
        {
            return Engine.Razor.Run(templateName, typeof(T), model);
        }
        catch (Exception ex)
        {
            _logger?.LogError("Failed to render text template {TemplateName}: {Error}", templateName, ex.Message);
            throw;
        }
    }
}

