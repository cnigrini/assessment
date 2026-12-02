using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Annuities.Infrastructure.Persistence;

// A message waiting to be published to RabbitMQ. PublishedAt stays empty until the Worker has published it.
// A business event has no Queue and goes to the events exchange. A piece of work names the one queue it is for.
public sealed class OutboxMessage
{
    public Guid Id { get; set; }

    public string Type { get; set; } = "";

    public string? Queue { get; set; }

    public string Payload { get; set; } = "";

    public DateTimeOffset OccurredAt { get; set; }

    // The trace of the request that raised the message, so the consumer's work joins the same trace.
    public string? TraceParent { get; set; }

    public DateTimeOffset? PublishedAt { get; set; }
}

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages");
        builder.Property(message => message.Type).HasMaxLength(100);
        builder.Property(message => message.Queue).HasMaxLength(100);
        builder.Property(message => message.TraceParent).HasMaxLength(100);
        builder.Property(message => message.Payload).HasColumnType("jsonb");
        builder.HasIndex(message => message.PublishedAt);
    }
}
