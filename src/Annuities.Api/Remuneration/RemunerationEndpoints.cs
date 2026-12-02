using Annuities.Api.Auth;
using Annuities.Application.Remuneration;
using Annuities.Domain.Remuneration;

namespace Annuities.Api.Remuneration;

public sealed record RemunerationResponse(
    Guid PlanId,
    DateOnly InceptionDate,
    decimal AnnualPremium,
    int TermYears,
    decimal InitialCommission,
    decimal SecondYearCommission,
    DateOnly SecondYearCommissionDueOn,
    decimal Dif,
    decimal Score)
{
    public static RemunerationResponse From(PlanRemuneration remuneration)
    {
        return new RemunerationResponse(
            remuneration.PlanId,
            remuneration.InceptionDate,
            remuneration.Commission.AnnualPremium,
            remuneration.Commission.TermYears,
            remuneration.Commission.InitialCommission,
            remuneration.Commission.SecondYearCommission,
            remuneration.SecondYearCommissionDueOn,
            remuneration.Production.Dif,
            remuneration.Production.Score);
    }
}

public static class RemunerationEndpoints
{
    public static void MapRemunerationEndpoints(this WebApplication app)
    {
        app.MapGet("/plans/{planId:guid}/remuneration", GetRemuneration).RequireAuthorization(Policies.Reader);
    }

    private static async Task<IResult> GetRemuneration(Guid planId, GetRemunerationHandler handler)
    {
        var remuneration = await handler.HandleAsync(planId);

        return remuneration is null ? Results.NotFound() : Results.Ok(RemunerationResponse.From(remuneration));
    }
}
