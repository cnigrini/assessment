using Annuities.Application.Abstractions;
using Annuities.Domain.AnnuityAdministration;

namespace Annuities.Application.AnnuityAdministration;

public sealed class GetPlanHandler(IPlanRepository plans, ICurrentUser currentUser)
{
    // Advisers may only see their own plans. Another adviser's plan is treated as not found.
    public async Task<Plan?> HandleAsync(Guid planId)
    {
        var plan = await plans.GetAsync(planId);

        if (plan is null || (currentUser.IsAdviser && plan.AdviserId != currentUser.UserId))
        {
            return null;
        }

        return plan;
    }
}
