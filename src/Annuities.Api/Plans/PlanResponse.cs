using Annuities.Domain.AnnuityAdministration;
using Annuities.Domain.Common;

namespace Annuities.Api.Plans;

public sealed record CoverResponse(string Type, string PolicyNumber, decimal MonthlyAmount);

public sealed record PlanResponse(
    Guid Id,
    Guid ApplicationId,
    Guid QuoteId,
    string ProductCode,
    int ProductVersion,
    string Status,
    List<Person> Lives,
    string? TaxNumber,
    decimal SumAssured,
    DateOnly ScheduleIssuedOn,
    DateOnly InceptionDate,
    List<CoverResponse> Covers)
{
    public static PlanResponse From(Plan plan)
    {
        return new PlanResponse(
            plan.Id,
            plan.ApplicationId,
            plan.QuoteId,
            plan.ProductCode,
            plan.ProductVersion,
            plan.Status.ToString(),
            plan.LivesInOrder,
            plan.TaxNumber,
            plan.SumAssured,
            plan.ScheduleIssuedOn,
            plan.InceptionDate,
            plan.Covers.Select(cover => new CoverResponse(cover.Type.ToString(), cover.PolicyNumber, cover.MonthlyAmount)).ToList());
    }
}
