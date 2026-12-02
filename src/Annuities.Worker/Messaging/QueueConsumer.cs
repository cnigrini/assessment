using System.Text.Json;
using System.Text;
using Annuities.Infrastructure.Messaging;
using Annuities.Infrastructure.Telemetry;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Annuities.Worker.Messaging;

// Reads one queue and hands each message to the module's handler, in its own DI scope (its own unit of work).
// A message is acknowledged only after the handler has saved its change.
public abstract class QueueConsumer(IConnection connection, IServiceScopeFactory scopes, ILogger logger)
    : BackgroundService
{
    // Handle a few messages at a time, so a burst of messages does not overload the Worker.
    private const ushort PrefetchCount = 10;

    protected abstract string Queue { get; }

    // messageType says what the body holds, because one queue can carry more than one type of message.
    protected abstract Task HandleAsync(IServiceProvider services, Guid messageId, string messageType, ReadOnlyMemory<byte> body);

    protected static TMessage Read<TMessage>(ReadOnlyMemory<byte> body)
    {
        return JsonSerializer.Deserialize<TMessage>(body.Span, MessageJson.Options)!;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await channel.BasicQosAsync(prefetchSize: 0, PrefetchCount, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) => OnMessageAsync(channel, delivery);
        await channel.BasicConsumeAsync(Queue, autoAck: false, consumer, stoppingToken);

        // Keep the channel open until the Worker stops.
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private async Task OnMessageAsync(IChannel channel, BasicDeliverEventArgs delivery)
    {
        try
        {
            var messageId = Guid.Parse(delivery.BasicProperties.MessageId!);
            var messageType = delivery.BasicProperties.Type!;

            // Continue the trace that the message carries, so the handler's database work joins it.
            using var activity = Tracing.StartProcess(messageType, TraceParentOf(delivery));

            await using var scope = scopes.CreateAsyncScope();
            await HandleAsync(scope.ServiceProvider, messageId, messageType, delivery.Body);

            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
        }
        catch (Exception exception)
        {
            // Put back on the queue to try again. After the queue's delivery limit,
            // RabbitMQ moves it to the dead-letter queue.
            logger.LogError(exception, "Message {MessageId} on {Queue} failed", delivery.BasicProperties.MessageId, Queue);
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true);
        }
    }

    // RabbitMQ delivers header values as bytes.
    private static string? TraceParentOf(BasicDeliverEventArgs delivery)
    {
        var headers = delivery.BasicProperties.Headers;
        if (headers is not null && headers.TryGetValue(Tracing.TraceParentHeader, out var value) && value is byte[] bytes)
        {
            return Encoding.UTF8.GetString(bytes);
        }

        return null;
    }
}
