namespace GeneralWebApi.Application.Services.Outbox;

public interface IOutboxDispatcher
{
    /// <summary>
    /// Send the messages that are due
    /// </summary>
    Task DispatchAsync(CancellationToken cancellationToken = default);
}
