using Annuities.Application.Messages;
using Annuities.Application.Remuneration;
using Annuities.Infrastructure.Messaging;
using RabbitMQ.Client;

namespace Annuities.Worker.Messaging;

public sealed class RemunerationConsumer(IConnection connection, IServiceScopeFactory scopes, ILogger<RemunerationConsumer> logger)
    : QueueConsumer(connection, scopes, logger)
{
    protected override string Queue => RabbitMqTopology.RemunerationQueue;

    protected override Task HandleAsync(IServiceProvider services, Guid messageId, string messageType, ReadOnlyMemory<byte> body)
    {
        return services.GetRequiredService<RecordRemunerationHandler>().HandleAsync(messageId, Read<PolicyIncepted>(body));
    }
}
