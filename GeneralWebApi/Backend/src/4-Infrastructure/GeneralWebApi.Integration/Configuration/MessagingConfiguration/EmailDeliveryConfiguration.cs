using GeneralWebApi.Domain.Entities.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GeneralWebApi.Integration.Configuration.MessagingConfiguration;

public class EmailDeliveryConfiguration : IEntityTypeConfiguration<EmailDelivery>
{
    public void Configure(EntityTypeBuilder<EmailDelivery> builder)
    {
        builder.ToTable("EmailDeliveries");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Key).HasMaxLength(200).IsRequired();

        // Of two copies that arrive together, the index stops the second one when the row is new, the version when it exists
        builder.HasIndex(x => x.Key).IsUnique();
        builder.Property(x => x.Version).IsConcurrencyToken();
    }
}
