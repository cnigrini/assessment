using Annuities.Application.Abstractions;
using Annuities.Application.Quotation;
using Annuities.Domain.Applications;
using Annuities.Domain.Common;

namespace Annuities.Application.Applications;

public sealed record CaptureApplicationCommand(Guid QuoteId, string OwnerIdNumber, List<Person> Lives);

public sealed class CaptureApplicationHandler(
    IQuoteRepository quotes,
    IApplicationRepository applications,
    IEligibilityEvaluator eligibility,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider time)
{
    // Returns null if the quote does not exist or belongs to another adviser.
    public async Task<AnnuityApplication?> HandleAsync(CaptureApplicationCommand command)
    {
        var quote = await quotes.GetAsync(command.QuoteId);
        if (quote is null || quote.AdviserId != currentUser.UserId)
        {
            return null;
        }

        var ownerIsFirstLife = command.Lives.Count > 0 && command.Lives[0].IdNumber == command.OwnerIdNumber;
        var validation = await eligibility.EvaluateAsync(quote.ProductCode, Workflows.ApplicationValidation, new ApplicationFacts(ownerIsFirstLife));
        var failedRules = validation.Where(outcome => !outcome.Passed).ToList();
        if (failedRules.Count > 0)
        {
            throw new NotEligibleException(failedRules);
        }

        quote.Accept(time.Today());

        // Which requirements apply comes from the product's rules, e.g. medical evidence above R5m sum assured.
        var requirementFacts = new RequirementFacts(quote.Pricing!.SumAssured);
        var requirements = await eligibility.EvaluateAsync(quote.ProductCode, Workflows.OnboardingRequirements, requirementFacts);
        var requirementTypes = requirements.Where(outcome => outcome.Passed).Select(outcome => outcome.RuleName);

        var application = AnnuityApplication.Capture(quote, command.Lives, requirementTypes);

        applications.Add(application);
        auditLog.Record("ApplicationCaptured", nameof(AnnuityApplication), application.Id, new { application.QuoteId, Requirements = application.Requirements.Select(r => r.Type) });

        await unitOfWork.SaveChangesAsync();
        return application;
    }
}
