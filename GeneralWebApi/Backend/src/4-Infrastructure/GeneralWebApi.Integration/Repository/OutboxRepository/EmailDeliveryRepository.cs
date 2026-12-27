using GeneralWebApi.Domain.Entities.Messaging;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.Base;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Integration.Repository.OutboxRepository;

public class EmailDeliveryRepository : BaseRepository<EmailDelivery>, IEmailDeliveryRepository
{
    // Longer than sending takes, shorter than the retries of RabbitMQ, which then succeed after a crash
    private static readonly TimeSpan Reservation = TimeSpan.FromMinutes(2);

    public EmailDeliveryRepository(ApplicationDbContext context, ILogger<BaseRepository<EmailDelivery>> logger) : base(context, logger)
    {
    }

    public async Task<EmailDelivery?> TryClaimAsync(string key, CancellationToken cancellationToken = default)
    {
        var delivery = await FindAsync(key, cancellationToken);
        if (delivery?.SentAt != null)
            return delivery;
        if (delivery?.SendingUntil > DateTime.UtcNow)
            return null;

        if (delivery == null)
        {
            delivery = new EmailDelivery { Key = key };
            SetAuditFieldsForCreation(delivery);
            _dbSet.Add(delivery);
        }
        else
        {
            SetAuditFieldsForUpdate(delivery);
        }
        delivery.SendingUntil = DateTime.UtcNow + Reservation;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return delivery;
        }
        catch (DbUpdateException ex)
        {
            _context.Entry(delivery).State = EntityState.Detached; // Or the next save would fail too
            if (ex is DbUpdateConcurrencyException || await FindAsync(key, cancellationToken) != null)
                return null; // Another copy was faster
            throw;
        }
    }

    public async Task CompleteAsync(EmailDelivery delivery, bool sent, CancellationToken cancellationToken = default)
    {
        delivery.SendingUntil = null;
        delivery.SentAt = sent ? DateTime.UtcNow : null;
        await UpdateAsync(delivery, cancellationToken);
    }

    private Task<EmailDelivery?> FindAsync(string key, CancellationToken cancellationToken) =>
        _dbSet.FirstOrDefaultAsync(d => d.Key == key, cancellationToken);
}
