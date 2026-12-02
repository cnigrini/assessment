namespace Annuities.Application.Abstractions;

// Commits everything a use case changed (the business change and its audit entry) in one transaction.
public interface IUnitOfWork
{
    Task SaveChangesAsync();
}
