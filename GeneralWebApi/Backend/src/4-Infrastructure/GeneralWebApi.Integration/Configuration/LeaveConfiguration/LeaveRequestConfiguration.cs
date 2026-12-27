using GeneralWebApi.Domain.Entities.Leave;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GeneralWebApi.Integration.Configuration.LeaveConfiguration;

public class LeaveRequestConfiguration : IEntityTypeConfiguration<LeaveRequest>
{
    public void Configure(EntityTypeBuilder<LeaveRequest> builder)
    {
        builder.ToTable("LeaveRequests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();

        builder.Property(x => x.Type).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(20).IsRequired();
        builder.Property(x => x.DayPart).HasMaxLength(20);
        builder.Property(x => x.WorkingDays).HasPrecision(5, 1);
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.Property(x => x.DecidedBy).HasMaxLength(100);
        builder.Property(x => x.RejectionReason).HasMaxLength(500);

        // Checked on every update: of two people who decide at the same time, the second one fails
        builder.Property(x => x.Version).IsConcurrencyToken();

        builder.HasOne(x => x.Employee)
               .WithMany()
               .HasForeignKey(x => x.EmployeeId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.EmployeeId, x.StartDate });
        builder.HasIndex(x => x.Status);
    }
}
