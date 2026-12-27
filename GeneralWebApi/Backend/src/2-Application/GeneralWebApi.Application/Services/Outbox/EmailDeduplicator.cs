using GeneralWebApi.Integration.Repository.OutboxRepository;
using GeneralWebApi.Messaging.Services;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services.Outbox;

/// <summary>
/// Only a crash in the moment between the answer of the mail server and saving SentAt can still send an
/// email twice: a mail server and a database have no common transaction.
/// </summary>
public class EmailDeduplicator : IEmailDeduplicator
{
    private readonly IEmailDeliveryRepository _deliveryRepository;
    private readonly ILogger<EmailDeduplicator> _logger;

    public EmailDeduplicator(IEmailDeliveryRepository deliveryRepository, ILogger<EmailDeduplicator> logger)
    {
        _deliveryRepository = deliveryRepository;
        _logger = logger;
    }

    public async Task<bool> SendOnceAsync(string key, Func<Task<bool>> send, CancellationToken cancellationToken = default)
    {
        var delivery = await _deliveryRepository.TryClaimAsync(key, cancellationToken);
        if (delivery == null)
            return false;
        if (delivery.SentAt != null)
        {
            _logger.LogInformation("Email {Key} was already sent, the repeated message is ignored", key);
            return true;
        }

        var sent = await send();
        // Not cancelled any more: what was sent has to be remembered, also while the application stops
        await _deliveryRepository.CompleteAsync(delivery, sent, CancellationToken.None);
        return sent;
    }
}
