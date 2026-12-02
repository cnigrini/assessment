using Annuities.Domain.Applications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Annuities.Infrastructure.Persistence;

public sealed class ApplicationConfiguration : IEntityTypeConfiguration<AnnuityApplication>
{
    public void Configure(EntityTypeBuilder<AnnuityApplication> builder)
    {
        builder.ToTable("Applications");
        builder.HasKey(application => application.Id);

        builder.Property(application => application.AdviserId).HasMaxLength(100);
        builder.Property(application => application.ProductCode).HasMaxLength(20);
        builder.Property(application => application.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(application => application.FirstLifeIdNumber).HasMaxLength(20);
        builder.Property(application => application.TaxNumber).HasMaxLength(10);

        // Worked out from the lives and the first life's ID number, so not stored.
        builder.Ignore(application => application.FirstLife);
        builder.Ignore(application => application.LivesInOrder);

        builder.OwnsMany(application => application.Lives, lives =>
        {
            lives.ToTable("ApplicationLives");
            lives.Property(life => life.FullName).HasMaxLength(200);
            lives.Property(life => life.IdNumber).HasMaxLength(20);
        });

        builder.OwnsMany(application => application.Requirements, requirements =>
        {
            requirements.ToTable("ApplicationRequirements");
            requirements.HasKey(requirement => requirement.Id);

            // The domain creates the id, so a requirement added later (a new quote to accept) is saved as new.
            requirements.Property(requirement => requirement.Id).ValueGeneratedNever();
            requirements.Property(requirement => requirement.Type).HasMaxLength(50);
            requirements.Property(requirement => requirement.PersonIdNumber).HasMaxLength(20);
        });
    }
}
