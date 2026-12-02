using Annuities.Application.Servicing;
using Annuities.Domain.Servicing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Annuities.Infrastructure.Persistence;

public sealed class DeathNotificationConfiguration : IEntityTypeConfiguration<DeathNotification>
{
    public void Configure(EntityTypeBuilder<DeathNotification> builder)
    {
        builder.ToTable("DeathNotifications");
        builder.Property(notification => notification.PersonIdNumber).HasMaxLength(20);
        builder.Property(notification => notification.ReportedBy).HasMaxLength(200);
        builder.Property(notification => notification.Channel).HasMaxLength(50);

        // A death is notified once per life.
        builder.HasIndex(notification => new { notification.PlanId, notification.PersonIdNumber }).IsUnique();
    }
}

public sealed class DeathNotificationRepository(AnnuitiesDbContext db) : IDeathNotificationRepository
{
    public void Add(DeathNotification notification)
    {
        db.DeathNotifications.Add(notification);
    }

    public Task<bool> ExistsAsync(Guid planId, string personIdNumber)
    {
        return db.DeathNotifications.AnyAsync(notification => notification.PlanId == planId && notification.PersonIdNumber == personIdNumber);
    }
}
