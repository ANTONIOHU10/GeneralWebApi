using GeneralWebApi.Domain.Entities.Base;

namespace GeneralWebApi.Domain.Entities.Messaging;

/// <summary>
/// A message that is saved in the same transaction as the change it reports, and sent afterwards in the background.
/// It is sent at least once: after a crash between sending and saving ProcessedAt it is sent again, and
/// EmailDelivery stops the second email.
/// </summary>
public class OutboxMessage : BaseEntity
{
    // Name of the message class
    public string Type { get; set; } = string.Empty;

    // The message as JSON; emptied when it is sent, because it contains personal data
    public string Payload { get; set; } = string.Empty;

    public DateTime? ProcessedAt { get; set; }
    public DateTime NextAttemptAt { get; set; }
    public int Attempts { get; set; }
}
