using Annuities.Application.Messages;
using RabbitMQ.Client;

namespace Annuities.Infrastructure.Messaging;

// The exchanges and queues the platform uses. Declaring them is safe to repeat, so the Worker does it on every start.
public static class RabbitMqTopology
{
    // Business events. The routing key is the message type, for example policy.incepted.
    public const string EventsExchange = "annuities.events";

    // Messages that failed too many times end up here, to be investigated and replayed.
    public const string DeadLetterExchange = "annuities.dead-letter";
    public const string DeadLetterQueue = "annuities.dead-letter";

    // Each consuming module has its own queue for events, bound to the event types it needs.
    public const string RemunerationQueue = "remuneration.policy-events";
    public const string PaymentsQueue = "payments.policy-events";

    // A work queue: each payment instruction is sent to the bank by exactly one dispatcher.
    public const string PaymentDispatchQueue = DispatchPayment.Queue;

    // A message is tried this many times before it is dead-lettered, so one bad message never blocks the queue.
    private const int DeliveryLimit = 5;

    public static async Task DeclareAsync(IConnection connection)
    {
        await using var channel = await connection.CreateChannelAsync();

        await channel.ExchangeDeclareAsync(EventsExchange, ExchangeType.Topic, durable: true);
        await channel.ExchangeDeclareAsync(DeadLetterExchange, ExchangeType.Fanout, durable: true);
        await channel.QueueDeclareAsync(DeadLetterQueue, durable: true, exclusive: false, autoDelete: false);
        await channel.QueueBindAsync(DeadLetterQueue, DeadLetterExchange, routingKey: "");

        await DeclareQueueAsync(channel, RemunerationQueue);
        await channel.QueueBindAsync(RemunerationQueue, EventsExchange, PolicyIncepted.MessageType);

        await DeclareQueueAsync(channel, PaymentsQueue);
        await channel.QueueBindAsync(PaymentsQueue, EventsExchange, PolicyIncepted.MessageType);
        await channel.QueueBindAsync(PaymentsQueue, EventsExchange, LifeDeathNotified.MessageType);

        // Work messages are sent straight to this queue, not through the events exchange.
        await DeclareQueueAsync(channel, PaymentDispatchQueue);
    }

    private static async Task DeclareQueueAsync(IChannel channel, string queue)
    {
        // Quorum queues count deliveries, so RabbitMQ itself caps the retries and then dead-letters the message.
        var arguments = new Dictionary<string, object?>
        {
            ["x-queue-type"] = "quorum",
            ["x-delivery-limit"] = DeliveryLimit,
            ["x-dead-letter-exchange"] = DeadLetterExchange,
        };

        await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false, arguments);
    }
}
