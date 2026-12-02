namespace Annuities.Application.Abstractions;

// Messages for other modules. They are saved in the same transaction as the change that raised them,
// and the Worker publishes them to RabbitMQ afterwards, so a message is never lost or sent for a change that failed.
public interface IOutbox
{
    // A business event: a fact that any module may react to, for example policy.incepted.
    void PublishEvent(string eventType, object message);

    // A piece of work for exactly one queue, for example sending one payment to the bank.
    void SendWork(string queue, object message);
}
