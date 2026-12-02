using System.Text.Json;
using System.Text.Json.Serialization;
using Annuities.Application.Abstractions;

namespace Annuities.Infrastructure.Persistence;

// Adds the entry to the current unit of work, so it is saved in the same transaction as the change.
public sealed class AuditLog(AnnuitiesDbContext db, ICurrentUser currentUser, TimeProvider time) : IAuditLog
{
    private static readonly JsonSerializerOptions JsonOptions = new() { Converters = { new JsonStringEnumConverter() } };

    public void Record(string action, string recordType, Guid recordId, object details)
    {
        db.AuditEntries.Add(new AuditEntry
        {
            OccurredAt = time.GetUtcNow(),
            Actor = currentUser.UserId,
            Action = action,
            RecordType = recordType,
            RecordId = recordId,
            Details = JsonSerializer.Serialize(details, JsonOptions),
        });
    }
}
