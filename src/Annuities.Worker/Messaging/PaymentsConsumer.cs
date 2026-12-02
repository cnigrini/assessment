using Annuities.Application.Messages;
using Annuities.Application.Payments;
using Annuities.Infrastructure.Messaging;
using RabbitMQ.Client;

namespace Annuities.Worker.Messaging;

public sealed class PaymentsConsumer(IConnection connection, IServiceScopeFactory scopes, ILogger<PaymentsConsumer> logger)
    : QueueConsumer(connection, scopes, logger)
{
    protected override string Queue => RabbitMqTopology.PaymentsQueue;

    // Payments' queue carries two business events.
    protected override Task HandleAsync(IServiceProvider services, Guid messageId, string messageType, ReadOnlyMemory<byte> body)
    {
        return messageType switch
        {
            PolicyIncepted.MessageType =>
                services.GetRequiredService<CreateIncomeScheduleHandler>().HandleAsync(messageId, Read<PolicyIncepted>(body)),
            LifeDeathNotified.MessageType =>
                services.GetRequiredService<StopPaymentsHandler>().HandleAsync(messageId, Read<LifeDeathNotified>(body)),
            _ => throw new InvalidOperationException($"Payments does not handle {messageType} messages."),
        };
    }
}
