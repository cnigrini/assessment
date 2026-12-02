using System.Diagnostics.Metrics;
using Annuities.Domain.Payments;
using Annuities.Domain.Quotation;

namespace Annuities.Application;

// Business counters for the Grafana dashboards. They are recorded after the change is saved.
// When nothing is listening (for example in the tests), recording them does nothing.
public static class BusinessMetrics
{
    public const string MeterName = "Annuities";

    private static readonly Meter Meter = new(MeterName);
    private static readonly Counter<long> Quotes = Meter.CreateCounter<long>("annuities.quotes.created", description: "Quotes created, by product and status");
    private static readonly Counter<double> PaymentRunNet = Meter.CreateCounter<double>("annuities.payment_run.net_amount", unit: "ZAR", description: "Net income queued by payment runs");
    private static readonly Counter<long> Payments = Meter.CreateCounter<long>("annuities.payments", description: "Payments reaching a status, for example OutcomeUnknown");

    public static void QuoteCreated(string productCode, QuoteStatus status)
    {
        Quotes.Add(1, new KeyValuePair<string, object?>("product", productCode), new KeyValuePair<string, object?>("status", status.ToString()));
    }

    public static void PaymentRunCompleted(PaymentRun run)
    {
        PaymentRunNet.Add((double)run.TotalNet);
        PaymentsReachedStatus(PaymentStatus.Queued, run.InstructionCount);
    }

    public static void PaymentsReachedStatus(PaymentStatus status, int count)
    {
        Payments.Add(count, new KeyValuePair<string, object?>("status", status.ToString()));
    }
}
