using Annuities.Application.Abstractions;
using Annuities.Domain.AnnuityAdministration;

namespace Annuities.Application.AnnuityAdministration;

// An adviser sees only their own plans; an administrator sees all.
public sealed class ListPlansHandler(IPlanRepository plans, ICurrentUser currentUser)
{
    public Task<List<Plan>> HandleAsync()
    {
        return plans.ListAsync(currentUser.IsAdviser ? currentUser.UserId : null);
    }
}
