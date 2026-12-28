using GeneralWebApi.Domain.Entities.Benefits;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GeneralWebApi.Integration.Configuration.BenefitsConfiguration;

public class BenefitTypeConfiguration : IEntityTypeConfiguration<BenefitType>
{
    public void Configure(EntityTypeBuilder<BenefitType> builder)
    {
        builder.ToTable("BenefitTypes");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Name).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Key).HasMaxLength(30);
        builder.Property(x => x.Kind).HasMaxLength(20).IsRequired();
        builder.HasIndex(x => x.Name).IsUnique().HasFilter("[IsDeleted] = 0");

        // Added once by the migration. Admins can rename, deactivate or delete them
        builder.HasData(
            New(1, "Bonus", "Bonus", BenefitKinds.OneTime),
            New(2, "Performance bonus", "PerformanceBonus", BenefitKinds.OneTime),
            New(3, "Allowance", "Allowance", BenefitKinds.Monthly),
            New(4, "Meal vouchers", "MealVouchers", BenefitKinds.Units));
    }

    private static BenefitType New(int id, string name, string key, string kind) => new()
    {
        Id = id, Name = name, Key = key, Kind = kind, SortOrder = id, CreatedAt = new DateTime(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc)
    };
}
