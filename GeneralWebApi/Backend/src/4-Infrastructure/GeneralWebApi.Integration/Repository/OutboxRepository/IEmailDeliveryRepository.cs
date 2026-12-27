using GeneralWebApi.Domain.Entities.Messaging;
using GeneralWebApi.Integration.Repository.Base;

namespace GeneralWebApi.Integration.Repository.OutboxRepository;

public interface IEmailDeliveryRepository : IBaseRepository<EmailDelivery>
{
    /// <summary>
    /// Reserve the right to send an email. Null if another copy of the message has it at the moment;
    /// if SentAt is set, there is nothing left to do.
    /// </summary>
    Task<EmailDelivery?> TryClaimAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// End the reservation: the email was sent, or can be tried again
    /// </summary>
    Task CompleteAsync(EmailDelivery delivery, bool sent, CancellationToken cancellationToken = default);
}
