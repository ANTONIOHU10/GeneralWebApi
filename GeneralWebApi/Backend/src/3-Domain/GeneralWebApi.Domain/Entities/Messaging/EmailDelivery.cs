using GeneralWebApi.Domain.Entities.Base;

namespace GeneralWebApi.Domain.Entities.Messaging;

/// <summary>
/// Remembers that an email was sent, so that a message that arrives twice does not send it twice
/// </summary>
public class EmailDelivery : BaseEntity
{
    // Identifies the email, not the recipient: the same for every copy of the message
    public string Key { get; set; } = string.Empty;

    // While one copy is being sent, the others wait. After a crash the reservation runs out.
    public DateTime? SendingUntil { get; set; }

    public DateTime? SentAt { get; set; }
}
