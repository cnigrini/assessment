using Annuities.Application.Remuneration;
using Annuities.Domain.Remuneration;
using Microsoft.EntityFrameworkCore;

namespace Annuities.Infrastructure.Persistence;

public sealed class RemunerationRepository(AnnuitiesDbContext db) : IRemunerationRepository
{
    public void Add(PlanRemuneration remuneration)
    {
        db.Remunerations.Add(remuneration);
    }

    public Task<PlanRemuneration?> GetForPlanAsync(Guid planId)
    {
        return db.Remunerations.SingleOrDefaultAsync(remuneration => remuneration.PlanId == planId);
    }
}
