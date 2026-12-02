using Annuities.Domain.Applications;
using Annuities.Domain.Common;

namespace Annuities.Api.Applications;

public sealed record RequirementResponse(Guid Id, string Type, string? PersonIdNumber, DateOnly? CompletedOn);

public sealed record ApplicationResponse(
    Guid Id,
    Guid QuoteId,
    Guid? NewQuoteId,
    string Status,
    List<Person> Lives,
    List<RequirementResponse> Requirements,
    string? TaxNumber,
    DateOnly? FundsClearedOn,
    Guid? PlanId)
{
    public static ApplicationResponse From(AnnuityApplication application)
    {
        return new ApplicationResponse(
            application.Id,
            application.QuoteId,
            application.NewQuoteId,
            application.Status.ToString(),
            application.LivesInOrder,
            application.Requirements
                .Select(requirement => new RequirementResponse(requirement.Id, requirement.Type, requirement.PersonIdNumber, requirement.CompletedOn))
                .ToList(),
            application.TaxNumber,
            application.FundsClearedOn,
            application.PlanId);
    }
}
