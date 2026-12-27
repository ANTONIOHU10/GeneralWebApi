using GeneralWebApi.Domain.Entities.Messaging;
using GeneralWebApi.Integration.Repository.Base;

namespace GeneralWebApi.Integration.Repository.OutboxRepository;

public interface IOutboxRepository : IBaseRepository<OutboxMessage>
{
    /// <summary>
    /// Add a message without saving: the next save, the one of the change itself, writes both or neither
    /// </summary>
    void Enqueue<T>(T message) where T : class;

    /// <summary>
    /// Messages to send now, oldest first
    /// </summary>
    Task<List<OutboxMessage>> GetDueAsync(int count, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reserve a message until its next attempt. False if another server was faster.
    /// </summary>
    Task<bool> TryClaimAsync(OutboxMessage message, CancellationToken cancellationToken = default);

    Task CompleteAsync(OutboxMessage message, CancellationToken cancellationToken = default);
}
