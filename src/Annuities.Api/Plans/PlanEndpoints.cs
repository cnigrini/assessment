using Annuities.Api.Auth;
using Annuities.Application.AnnuityAdministration;

namespace Annuities.Api.Plans;

public static class PlanEndpoints
{
    public static void MapPlanEndpoints(this WebApplication app)
    {
        app.MapGet("/plans", ListPlans).RequireAuthorization(Policies.Reader);
        app.MapGet("/plans/{planId:guid}", GetPlan).RequireAuthorization(Policies.Reader);
    }

    private static async Task<IResult> ListPlans(ListPlansHandler handler)
    {
        var plans = await handler.HandleAsync();

        return Results.Ok(plans.Select(PlanResponse.From).ToList());
    }

    private static async Task<IResult> GetPlan(Guid planId, GetPlanHandler handler)
    {
        var plan = await handler.HandleAsync(planId);

        return plan is null ? Results.NotFound() : Results.Ok(PlanResponse.From(plan));
    }
}
