using Annuities.Domain.Servicing;

namespace Annuities.Application.Servicing;

public interface IDeathNotificationRepository
{
    void Add(DeathNotification notification);

    Task<bool> ExistsAsync(Guid planId, string personIdNumber);
}
