using Annuities.Domain.Remuneration;

namespace Annuities.Application.Remuneration;

public interface IRemunerationRepository
{
    void Add(PlanRemuneration remuneration);

    Task<PlanRemuneration?> GetForPlanAsync(Guid planId);
}
