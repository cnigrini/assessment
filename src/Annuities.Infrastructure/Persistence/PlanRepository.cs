using Annuities.Application.AnnuityAdministration;
using Annuities.Domain.AnnuityAdministration;
using Microsoft.EntityFrameworkCore;

namespace Annuities.Infrastructure.Persistence;

public sealed class PlanRepository(AnnuitiesDbContext db) : IPlanRepository
{
    private const int MaximumListed = 100;

    public void Add(Plan plan)
    {
        db.Plans.Add(plan);
    }

    public Task<Plan?> GetAsync(Guid planId)
    {
        return db.Plans.SingleOrDefaultAsync(plan => plan.Id == planId);
    }

    public Task<List<Plan>> ListAsync(string? adviserId)
    {
        return db.Plans
            .Where(plan => adviserId == null || plan.AdviserId == adviserId)
            .OrderByDescending(plan => plan.ScheduleIssuedOn)
            .ThenBy(plan => plan.Id)
            .Take(MaximumListed)
            .ToListAsync();
    }
}
