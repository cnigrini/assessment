using Annuities.Application.Abstractions;
using Annuities.Application.AnnuityAdministration;
using Annuities.Application.Messages;
using Annuities.Application.Quotation;
using Annuities.Domain.AnnuityAdministration;
using Annuities.Domain.Applications;
using Annuities.Domain.Common;
using Annuities.Domain.Quotation;

namespace Annuities.Application.Applications;

// Appendix A2: the plan starts once funds have cleared and every requirement is met.
// Called after each step that could be the last one: a requirement, cleared funds or a new quote accepted.
public sealed class PlanActivation(
    IQuoteRepository quotes,
    IPlanRepository plans,
    IEligibilityEvaluator eligibility,
    IOutbox outbox,
    IAuditLog auditLog,
    BusinessCalendar calendar)
{
    public async Task ActivateIfReadyAsync(AnnuityApplication application)
    {
        if (!application.IsReadyForActivation)
        {
            return;
        }

        var quote = await quotes.GetAsync(application.QuoteId)
            ?? throw new InvalidOperationException($"Quote {application.QuoteId} was not found.");

        var inceptionDate = new InceptionDateRule(calendar).InceptionDate(application.RequirementsMetOn);
        await CheckStillEligibleAsync(application, quote, inceptionDate);

        var plan = Plan.Activate(application, quote, inceptionDate);

        plans.Add(plan);
        application.MarkActivated(plan.Id);
        auditLog.Record("PlanActivated", nameof(Plan), plan.Id, new { plan.ApplicationId, plan.ScheduleIssuedOn, plan.InceptionDate });
        outbox.PublishEvent(PolicyIncepted.MessageType, PolicyInceptedFor(plan, quote));
    }

    // Appendix A2: every life must be 55 to 85 next birthday at inception. The quote checked the expected
    // inception date, but the actual date can be later, so the product's quote rules are run again (assumption AG2).
    // If they fail, the step that would have started the plan is rejected and nothing is saved.
    private async Task CheckStillEligibleAsync(AnnuityApplication application, Quote quote, DateOnly inceptionDate)
    {
        var ages = application.Lives.Select(life => AgeCalculator.AgeNextBirthday(life.DateOfBirth, inceptionDate)).ToList();
        var facts = new QuoteFacts(ages.Min(), ages.Max(), quote.PurchaseAmount);

        var outcomes = await eligibility.EvaluateAsync(quote.ProductCode, Workflows.QuoteEligibility, facts);
        var failedRules = outcomes.Where(outcome => !outcome.Passed).ToList();

        if (failedRules.Count > 0)
        {
            throw new NotEligibleException(failedRules);
        }
    }

    private static PolicyIncepted PolicyInceptedFor(Plan plan, Quote quote)
    {
        // The annuitant is the first life (assumption PY1). The younger life has the later date of birth (AG3).
        var annuitant = plan.FirstLife;
        var youngestDateOfBirth = plan.Lives.Max(life => life.DateOfBirth);

        return new PolicyIncepted(
            plan.Id,
            plan.ProductCode,
            plan.AdviserId,
            plan.InceptionDate,
            quote.PurchaseAmount,
            quote.Pricing!.CplcMonthlyPremium,
            quote.Pricing.GrossMonthlyIncome,
            AgeCalculator.AgeNextBirthday(youngestDateOfBirth, plan.InceptionDate),
            annuitant.DateOfBirth,
            annuitant.FullName);
    }
}
