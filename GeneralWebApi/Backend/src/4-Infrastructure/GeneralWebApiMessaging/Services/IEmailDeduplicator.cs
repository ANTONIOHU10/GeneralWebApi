namespace GeneralWebApi.Messaging.Services;

/// <summary>
/// Messages can arrive more than once; their email is sent once
/// </summary>
public interface IEmailDeduplicator
{
    /// <summary>
    /// Run <paramref name="send"/> unless the email with this key was already sent
    /// </summary>
    /// <returns>True if it was sent now or before; false if it has to be tried again</returns>
    Task<bool> SendOnceAsync(string key, Func<Task<bool>> send, CancellationToken cancellationToken = default);
}
