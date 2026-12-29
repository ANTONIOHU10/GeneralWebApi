using GeneralWebApi.Domain.Entities.Policies;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GeneralWebApi.Integration.Configuration.PoliciesConfiguration;

public class CompanyPolicyConfiguration : IEntityTypeConfiguration<CompanyPolicy>
{
    public void Configure(EntityTypeBuilder<CompanyPolicy> builder)
    {
        builder.ToTable("CompanyPolicies");
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Access).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Version).IsConcurrencyToken();
    }
}

public class PolicyPassageConfiguration : IEntityTypeConfiguration<PolicyPassage>
{
    public void Configure(EntityTypeBuilder<PolicyPassage> builder)
    {
        builder.ToTable("PolicyPassages");
        builder.Property(x => x.Heading).IsRequired();
        builder.Property(x => x.VectorKey).HasMaxLength(64).IsRequired();
        builder.HasOne(x => x.Policy).WithMany(x => x.Passages).HasForeignKey(x => x.PolicyId).OnDelete(DeleteBehavior.Cascade);
        // Two instances of the API can calculate the same vectors at the same time
        builder.HasIndex(x => new { x.PolicyId, x.VectorKey }).IsUnique();
    }
}
