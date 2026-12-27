using GeneralWebApi.Domain.Entities.SelfService;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GeneralWebApi.Integration.Configuration.SelfServiceConfiguration;

public class ContactChangeRequestConfiguration : IEntityTypeConfiguration<ContactChangeRequest>
{
    public void Configure(EntityTypeBuilder<ContactChangeRequest> builder)
    {
        builder.ToTable("ContactChangeRequests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();

        // Same lengths as in the employee
        builder.Property(x => x.PhoneNumber).HasMaxLength(20);
        builder.Property(x => x.Address).HasMaxLength(200);
        builder.Property(x => x.City).HasMaxLength(50);
        builder.Property(x => x.PostalCode).HasMaxLength(10);
        builder.Property(x => x.Country).HasMaxLength(50);
        builder.Property(x => x.Status).HasMaxLength(20).IsRequired();
        builder.Property(x => x.RejectionReason).HasMaxLength(500);

        // Checked on every update: of two people who decide at the same time, the second one fails
        builder.Property(x => x.Version).IsConcurrencyToken();

        builder.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.EmployeeId);
        // At most one open request for each employee, also when two are sent at the same time
        builder.HasIndex(x => x.EmployeeId, "IX_ContactChangeRequests_OnePending").IsUnique().HasFilter("[Status] = 'Pending' AND [IsDeleted] = 0");
    }
}
