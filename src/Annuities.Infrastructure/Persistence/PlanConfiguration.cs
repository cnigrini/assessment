using Annuities.Domain.AnnuityAdministration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Annuities.Infrastructure.Persistence;

public sealed class PlanConfiguration : IEntityTypeConfiguration<Plan>
{
    public void Configure(EntityTypeBuilder<Plan> builder)
    {
        builder.ToTable("Plans");
        builder.HasKey(plan => plan.Id);

        builder.Property(plan => plan.AdviserId).HasMaxLength(100);
        builder.Property(plan => plan.ProductCode).HasMaxLength(20);
        builder.Property(plan => plan.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(plan => plan.FirstLifeIdNumber).HasMaxLength(20);
        builder.Property(plan => plan.TaxNumber).HasMaxLength(10);

        // Worked out from the lives and the first life's ID number, so not stored.
        builder.Ignore(plan => plan.FirstLife);
        builder.Ignore(plan => plan.LivesInOrder);

        builder.OwnsMany(plan => plan.Lives, lives =>
        {
            lives.ToTable("PlanLives");
            lives.Property(life => life.FullName).HasMaxLength(200);
            lives.Property(life => life.IdNumber).HasMaxLength(20);
        });

        builder.OwnsMany(plan => plan.Covers, covers =>
        {
            covers.ToTable("PlanCovers");
            covers.Property(cover => cover.Type).HasConversion<string>().HasMaxLength(50);
            covers.Property(cover => cover.PolicyNumber).HasMaxLength(20);
            covers.HasIndex(cover => cover.PolicyNumber).IsUnique();
        });
    }
}
