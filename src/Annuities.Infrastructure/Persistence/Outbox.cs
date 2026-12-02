using System.Text.Json;
using Annuities.Application.Abstractions;
using Annuities.Infrastructure.Messaging;
using Annuities.Infrastructure.Telemetry;

namespace Annuities.Infrastructure.Persistence;

// Adds the message to the current unit of work, so it is saved in the same transaction as the change.
public sealed class Outbox(AnnuitiesDbContext db, TimeProvider time) : IOutbox
{
    public void PublishEvent(string eventType, object message)
    {
        Add(eventType, queue: null, message);
    }

    public void SendWork(string queue, object message)
    {
        Add(queue, queue, message);
    }

    private void Add(string type, string? queue, object message)
    {
        db.OutboxMessages.Add(new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Type = type,
            Queue = queue,
            Payload = JsonSerializer.Serialize(message, MessageJson.Options),
            OccurredAt = time.GetUtcNow(),
            TraceParent = Tracing.CurrentTraceParent,
        });
    }
}
