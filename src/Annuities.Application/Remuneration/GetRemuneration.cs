using Annuities.Application.Abstractions;
using Annuities.Domain.Remuneration;

namespace Annuities.Application.Remuneration;

public sealed class GetRemunerationHandler(IRemunerationRepository remunerations, ICurrentUser currentUser)
{
    // Advisers may only see their own remuneration. Another adviser's is treated as not found.
    // It is also not found until the Worker has handled policy.incepted for the plan.
    public async Task<PlanRemuneration?> HandleAsync(Guid planId)
    {
        var remuneration = await remunerations.GetForPlanAsync(planId);

        if (remuneration is null || (currentUser.IsAdviser && remuneration.AdviserId != currentUser.UserId))
        {
            return null;
        }

        return remuneration;
    }
}
