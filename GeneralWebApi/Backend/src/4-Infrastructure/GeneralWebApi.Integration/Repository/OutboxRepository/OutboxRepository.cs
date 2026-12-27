using System.Text.Json;
using GeneralWebApi.Domain.Entities.Messaging;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.Base;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Integration.Repository.OutboxRepository;

public class OutboxRepository : BaseRepository<OutboxMessage>, IOutboxRepository
{
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(1);

    // Nobody needs an email about something this old; it stays in the table without ProcessedAt
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromDays(7);

    public OutboxRepository(ApplicationDbContext context, ILogger<BaseRepository<OutboxMessage>> logger) : base(context, logger)
    {
    }

    public void Enqueue<T>(T message) where T : class
    {
        var entity = new OutboxMessage
        {
            Type = typeof(T).Name,
            Payload = JsonSerializer.Serialize(message),
            NextAttemptAt = DateTime.UtcNow
        };
        SetAuditFieldsForCreation(entity);
        _dbSet.Add(entity);
    }

    public async Task<List<OutboxMessage>> GetDueAsync(int count, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var oldest = now - GiveUpAfter;
        return await GetActiveAndEnabledEntities()
            .Where(m => m.ProcessedAt == null && m.NextAttemptAt <= now && m.CreatedAt > oldest)
            .OrderBy(m => m.Id)
            .Take(count)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> TryClaimAsync(OutboxMessage message, CancellationToken cancellationToken = default)
    {
        message.NextAttemptAt = DateTime.UtcNow + RetryAfter;
        message.Attempts++;
        SetAuditFieldsForUpdate(message);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            _context.Entry(message).State = EntityState.Detached; // Or the next save would fail too
            return false;
        }
    }

    public async Task CompleteAsync(OutboxMessage message, CancellationToken cancellationToken = default)
    {
        message.ProcessedAt = DateTime.UtcNow;
        message.Payload = string.Empty;
        await UpdateAsync(message, cancellationToken);
    }
}
