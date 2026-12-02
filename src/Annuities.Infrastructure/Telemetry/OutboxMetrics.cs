using System.Diagnostics.Metrics;

namespace Annuities.Infrastructure.Telemetry;

// Operational metrics from the outbox relay.
// A growing number of pending messages means messages are not getting through to RabbitMQ.
public static class OutboxMetrics
{
    public const string MeterName = "Annuities.Outbox";

    private static readonly Meter Meter = new(MeterName);
    private static readonly Counter<long> Published = Meter.CreateCounter<long>("annuities.messages.published", description: "Messages published to RabbitMQ, by type");
    private static int _pending;

    static OutboxMetrics()
    {
        Meter.CreateObservableGauge("annuities.outbox.pending", () => _pending, description: "Outbox messages not yet published");
    }

    public static void MessagePublished(string messageType)
    {
        Published.Add(1, new KeyValuePair<string, object?>("type", messageType));
    }

    public static void PendingMessages(int count)
    {
        _pending = count;
    }
}
