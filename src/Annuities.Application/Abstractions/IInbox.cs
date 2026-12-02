namespace Annuities.Application.Abstractions;

// RabbitMQ delivers a message at least once, so a consumer can receive the same message twice.
// Each consumer records the messages it has handled, in the same transaction as its own change.
public interface IInbox
{
    Task<bool> HasHandledAsync(Guid messageId, string consumer);

    void MarkHandled(Guid messageId, string consumer);
}
