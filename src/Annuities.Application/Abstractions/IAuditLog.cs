namespace Annuities.Application.Abstractions;

// The business audit trail: who did what to which record, and the inputs behind the decision.
// Entries are saved in the same transaction as the change they describe.
public interface IAuditLog
{
    void Record(string action, string recordType, Guid recordId, object details);
}
