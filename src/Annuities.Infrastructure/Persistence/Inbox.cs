using Annuities.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Annuities.Infrastructure.Persistence;

// If the same message is handled twice at the same moment, the second save fails on the primary key,
// the message is retried, and the retry then finds it here.
public sealed class Inbox(AnnuitiesDbContext db, TimeProvider time) : IInbox
{
    public Task<bool> HasHandledAsync(Guid messageId, string consumer)
    {
        return db.InboxMessages.AnyAsync(message => message.MessageId == messageId && message.Consumer == consumer);
    }

    public void MarkHandled(Guid messageId, string consumer)
    {
        db.InboxMessages.Add(new InboxMessage { MessageId = messageId, Consumer = consumer, HandledAt = time.GetUtcNow() });
    }
}
