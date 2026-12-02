using Annuities.Domain.Remuneration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Annuities.Infrastructure.Persistence;

public sealed class RemunerationConfiguration : IEntityTypeConfiguration<PlanRemuneration>
{
    public void Configure(EntityTypeBuilder<PlanRemuneration> builder)
    {
        builder.ToTable("PlanRemunerations");
        builder.Property(remuneration => remuneration.AdviserId).HasMaxLength(100);
        builder.HasIndex(remuneration => remuneration.PlanId).IsUnique();
        builder.OwnsOne(remuneration => remuneration.Commission);
        builder.OwnsOne(remuneration => remuneration.Production);
    }
}
