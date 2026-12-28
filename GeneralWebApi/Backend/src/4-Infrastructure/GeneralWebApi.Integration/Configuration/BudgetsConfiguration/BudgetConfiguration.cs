using GeneralWebApi.Domain.Entities.Budgets;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GeneralWebApi.Integration.Configuration.BudgetsConfiguration;

public class BudgetConfiguration : IEntityTypeConfiguration<Budget>
{
    public void Configure(EntityTypeBuilder<Budget> builder)
    {
        builder.ToTable("Budgets");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Total).HasColumnType("decimal(18,2)");
        builder.Property(x => x.Currency).HasMaxLength(3).IsRequired();

        // Checked on every update: of two people who change it at the same time, the second one fails
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => x.Year).IsUnique();
    }
}

public class DepartmentBudgetConfiguration : IEntityTypeConfiguration<DepartmentBudget>
{
    public void Configure(EntityTypeBuilder<DepartmentBudget> builder)
    {
        builder.ToTable("DepartmentBudgets");
        builder.HasKey(x => new { x.BudgetId, x.DepartmentId, x.Month });
        builder.Property(x => x.Amount).HasColumnType("decimal(18,2)");
        builder.HasOne(x => x.Budget).WithMany(x => x.Departments).HasForeignKey(x => x.BudgetId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
    }
}
