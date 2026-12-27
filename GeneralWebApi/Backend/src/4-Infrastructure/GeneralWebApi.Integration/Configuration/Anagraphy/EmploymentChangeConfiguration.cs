using GeneralWebApi.Domain.Entities.Anagraphy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GeneralWebApi.Integration.Configuration.Anagraphy;

public class EmploymentChangeConfiguration : IEntityTypeConfiguration<EmploymentChange>
{
    public void Configure(EntityTypeBuilder<EmploymentChange> builder)
    {
        builder.ToTable("EmploymentChanges");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();

        builder.Property(x => x.EmploymentStatus).HasMaxLength(20);
        builder.Property(x => x.EmploymentType).HasMaxLength(20);
        builder.Property(x => x.SalaryCurrency).HasMaxLength(3);
        builder.Property(x => x.Salary).HasColumnType("decimal(18,2)");

        builder.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Position).WithMany().HasForeignKey(x => x.PositionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Manager).WithMany().HasForeignKey(x => x.ManagerId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.EmployeeId, x.EffectiveDate });
    }
}
