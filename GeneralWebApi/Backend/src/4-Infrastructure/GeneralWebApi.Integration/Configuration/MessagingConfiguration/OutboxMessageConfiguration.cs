using GeneralWebApi.Domain.Entities.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GeneralWebApi.Integration.Configuration.MessagingConfiguration;

public class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();

        builder.Property(x => x.Type).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Payload).IsRequired();

        // Of two servers that take the same message, only the first one gets it
        builder.Property(x => x.Version).IsConcurrencyToken();

        // Read every few seconds: the index only contains what is not sent yet
        builder.HasIndex(x => x.NextAttemptAt).HasFilter("[ProcessedAt] IS NULL");
    }
}
