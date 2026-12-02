using Annuities.Application.Messages;
using Annuities.Application.Payments;
using Annuities.Infrastructure.Messaging;
using RabbitMQ.Client;

namespace Annuities.Worker.Messaging;

// Sends queued payments to the bank. The queue's prefetch limit caps how many are in flight at once,
// and if the bank is unavailable the message is retried up to the delivery limit, then dead-lettered.
public sealed class PaymentDispatchConsumer(IConnection connection, IServiceScopeFactory scopes, ILogger<PaymentDispatchConsumer> logger)
    : QueueConsumer(connection, scopes, logger)
{
    protected override string Queue => RabbitMqTopology.PaymentDispatchQueue;

    protected override Task HandleAsync(IServiceProvider services, Guid messageId, string messageType, ReadOnlyMemory<byte> body)
    {
        return services.GetRequiredService<DispatchPaymentHandler>().HandleAsync(Read<DispatchPayment>(body).PaymentReference);
    }
}
