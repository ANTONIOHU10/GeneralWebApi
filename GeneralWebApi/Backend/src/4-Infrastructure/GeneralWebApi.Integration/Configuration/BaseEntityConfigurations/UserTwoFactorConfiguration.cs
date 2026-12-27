using GeneralWebApi.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GeneralWebApi.Integration.Configuration.BaseEntityConfigurations;

public class UserTwoFactorConfiguration : IEntityTypeConfiguration<UserTwoFactor>
{
    public void Configure(EntityTypeBuilder<UserTwoFactor> builder)
    {
        builder.ToTable("UserTwoFactors");
        builder.HasKey(t => t.UserId);
        builder.Property(t => t.UserId).ValueGeneratedNever();
        builder.Property(t => t.Secret).HasMaxLength(200).IsRequired();
        builder.Property(t => t.RecoveryCodes).HasMaxLength(1000).IsRequired();

        builder.HasOne(t => t.User)
            .WithOne()
            .HasForeignKey<UserTwoFactor>(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
