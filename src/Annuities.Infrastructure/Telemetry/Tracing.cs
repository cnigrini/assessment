using System.Diagnostics;

namespace Annuities.Infrastructure.Telemetry;

// Our own spans. A message carries the W3C traceparent of the change that raised it,
// so one trace runs from the HTTP request, through the outbox and RabbitMQ, to the consumer.
public static class Tracing
{
    public const string SourceName = "Annuities";
    public const string TraceParentHeader = "traceparent";

    public static readonly ActivitySource Source = new(SourceName);

    // The trace of whatever is running now, to be saved with an outbox message.
    public static string? CurrentTraceParent => Activity.Current?.Id;

    public static Activity? StartPublish(string messageType, string? traceParent)
    {
        return Start($"publish {messageType}", ActivityKind.Producer, traceParent);
    }

    public static Activity? StartProcess(string messageType, string? traceParent)
    {
        return Start($"process {messageType}", ActivityKind.Consumer, traceParent);
    }

    // If there is no traceparent, or it cannot be read, the span starts a new trace.
    private static Activity? Start(string name, ActivityKind kind, string? traceParent)
    {
        ActivityContext.TryParse(traceParent, null, out var parent);
        return Source.StartActivity(name, kind, parent);
    }
}
