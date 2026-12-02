using System.Text;
using Annuities.Infrastructure.Messaging;
using Annuities.Infrastructure.Persistence;
using Annuities.Infrastructure.Telemetry;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;

namespace Annuities.Worker.Messaging;

// Publishes the messages waiting in the outbox to RabbitMQ, oldest first.
public sealed class OutboxRelay(IConnection connection, IServiceScopeFactory scopes, TimeProvider time, ILogger<OutboxRelay> logger)
    : BackgroundService
{
    private const int BatchSize = 50;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // With publisher confirms, each publish waits until RabbitMQ has stored the message.
        var options = new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);
        await using var channel = await connection.CreateChannelAsync(options, stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PublishPendingMessagesAsync(channel, stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // The messages stay in the outbox and are tried again on the next round.
                logger.LogError(exception, "Publishing outbox messages failed");
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }

    private async Task PublishPendingMessagesAsync(IChannel channel, CancellationToken stoppingToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AnnuitiesDbContext>();

        var pending = await db.OutboxMessages
            .Where(message => message.PublishedAt == null)
            .OrderBy(message => message.OccurredAt)
            .Take(BatchSize)
            .ToListAsync(stoppingToken);

        foreach (var message in pending)
        {
            // A span in the trace of the request that raised the message. Its traceparent goes with the message.
            using var activity = Tracing.StartPublish(message.Type, message.TraceParent);

            var properties = new BasicProperties
            {
                MessageId = message.Id.ToString(),
                Type = message.Type,
                ContentType = "application/json",
                DeliveryMode = DeliveryModes.Persistent,
                Headers = new Dictionary<string, object?> { [Tracing.TraceParentHeader] = activity?.Id ?? message.TraceParent },
            };

            // A business event goes to the events exchange, routed by its type.
            // A piece of work goes straight to its queue, through RabbitMQ's default exchange.
            var exchange = message.Queue is null ? RabbitMqTopology.EventsExchange : "";
            var routingKey = message.Queue ?? message.Type;

            await channel.BasicPublishAsync(
                exchange,
                routingKey,
                mandatory: false,
                properties,
                Encoding.UTF8.GetBytes(message.Payload),
                stoppingToken);

            // If the Worker stops after publishing but before this is saved, the message is published again
            // on the next start. That is why every consumer is safe to run twice: event consumers check
            // their inbox, and the payment dispatcher only sends a payment that is still Queued.
            message.PublishedAt = time.GetUtcNow();
            await db.SaveChangesAsync(stoppingToken);

            OutboxMetrics.MessagePublished(message.Type);
            logger.LogInformation("Published {MessageType} {MessageId}", message.Type, message.Id);
        }

        OutboxMetrics.PendingMessages(await db.OutboxMessages.CountAsync(message => message.PublishedAt == null, stoppingToken));
    }
}
