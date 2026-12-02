using Annuities.Domain.Common;
using Annuities.Domain.Quotation;

namespace Annuities.Domain.Applications;

public enum ApplicationStatus
{
    AwaitingRequirements,
    RequoteRequired,
    Completed,
}

// An application for a product, captured from an accepted quote. It collects the onboarding
// requirements and the cleared funds, and is completed when the plan is activated.
public sealed class AnnuityApplication
{
    // Appendix A2: identity, address and source of funds are verified for every life insured.
    private static readonly string[] PerPersonRequirements =
        ["IDENTITY_VERIFICATION", "ADDRESS_VERIFICATION", "SOURCE_OF_FUNDS_VERIFICATION"];

    private const string AcceptNewQuoteRequirement = "ACCEPT_NEW_QUOTE";

    // Appendix A2: every annuitant must have a tax number. Completing this requirement records the number.
    private const string TaxNumberRequirement = "TAX_NUMBER";

    private AnnuityApplication()
    {
    }

    public Guid Id { get; private set; }

    public Guid QuoteId { get; private set; }

    public Guid? NewQuoteId { get; private set; }

    public string AdviserId { get; private set; } = "";

    public string ProductCode { get; private set; } = "";

    public List<Person> Lives { get; private set; } = [];

    // The first life is the policy owner for compulsory money and the annuitant (assumption PY1).
    // It is recorded explicitly, because the database does not keep the order of the lives.
    public string FirstLifeIdNumber { get; private set; } = "";

    public Person FirstLife => Lives.First(life => life.IdNumber == FirstLifeIdNumber);

    // The lives with the first life first, for showing them in the right order.
    public List<Person> LivesInOrder => [FirstLife, .. Lives.Where(life => life.IdNumber != FirstLifeIdNumber)];

    public List<Requirement> Requirements { get; private set; } = [];

    public string? TaxNumber { get; private set; }

    public DateOnly? FundsClearedOn { get; private set; }

    public ApplicationStatus Status { get; private set; }

    public Guid? PlanId { get; private set; }

    // requirementTypes come from the product's onboarding-requirements rules.
    public static AnnuityApplication Capture(Quote quote, List<Person> lives, IEnumerable<string> requirementTypes)
    {
        var quotedDatesOfBirth = quote.LivesDatesOfBirth;
        if (!lives.Select(life => life.DateOfBirth).SequenceEqual(quotedDatesOfBirth))
        {
            throw new BusinessRuleException("LIVES_DO_NOT_MATCH_QUOTE", "The lives insured must have the dates of birth that were quoted.");
        }

        var application = new AnnuityApplication
        {
            Id = Guid.NewGuid(),
            QuoteId = quote.Id,
            AdviserId = quote.AdviserId,
            ProductCode = quote.ProductCode,
            Lives = lives,
            FirstLifeIdNumber = lives[0].IdNumber,
            Status = ApplicationStatus.AwaitingRequirements,
        };

        foreach (var type in requirementTypes)
        {
            if (PerPersonRequirements.Contains(type))
            {
                application.Requirements.AddRange(lives.Select(life => new Requirement(type, life.IdNumber)));
            }
            else
            {
                application.Requirements.Add(new Requirement(type, null));
            }
        }

        return application;
    }

    public void CompleteRequirement(Guid requirementId, DateOnly completedOn)
    {
        var requirement = Requirements.SingleOrDefault(candidate => candidate.Id == requirementId)
            ?? throw new BusinessRuleException("REQUIREMENT_NOT_FOUND", "The application has no such requirement.");

        if (requirement.Type == AcceptNewQuoteRequirement)
        {
            throw new BusinessRuleException("ACCEPT_NEW_QUOTE_INSTEAD", "Accept the new quote to complete this requirement.");
        }

        if (requirement.Type == TaxNumberRequirement)
        {
            throw new BusinessRuleException("RECORD_TAX_NUMBER_INSTEAD", "Record the annuitant's tax number to complete this requirement.");
        }

        requirement.Complete(completedOn);
    }

    // Assumption Q11: a South African income tax number has 10 digits.
    public void RecordTaxNumber(string taxNumber, DateOnly recordedOn)
    {
        var requirement = Requirements.SingleOrDefault(candidate => candidate.Type == TaxNumberRequirement)
            ?? throw new BusinessRuleException("REQUIREMENT_NOT_FOUND", "The application has no tax number requirement.");

        if (taxNumber.Length != 10 || !taxNumber.All(char.IsAsciiDigit))
        {
            throw new BusinessRuleException("INVALID_TAX_NUMBER", "A tax number has 10 digits.");
        }

        TaxNumber = taxNumber;
        requirement.Complete(recordedOn);
    }

    public void RecordFundsCleared(DateOnly clearedOn)
    {
        if (FundsClearedOn is not null)
        {
            throw new BusinessRuleException("FUNDS_ALREADY_CLEARED", "Cleared funds have already been recorded.");
        }

        FundsClearedOn = clearedOn;
    }

    // Appendix A2: if funds clear after the quote has expired, a new quote is needed. The client must accept it.
    public void RequireNewQuote(Guid newQuoteId)
    {
        NewQuoteId = newQuoteId;
        Status = ApplicationStatus.RequoteRequired;
        Requirements.Add(new Requirement(AcceptNewQuoteRequirement, null));
    }

    public void AcceptNewQuote(DateOnly acceptedOn)
    {
        if (Status != ApplicationStatus.RequoteRequired || NewQuoteId is null)
        {
            throw new BusinessRuleException("NO_NEW_QUOTE", "There is no new quote to accept.");
        }

        QuoteId = NewQuoteId.Value;
        NewQuoteId = null;
        Requirements.Single(requirement => requirement.Type == AcceptNewQuoteRequirement && !requirement.IsCompleted).Complete(acceptedOn);
        Status = ApplicationStatus.AwaitingRequirements;
    }

    public bool IsReadyForActivation =>
        Status == ApplicationStatus.AwaitingRequirements
        && FundsClearedOn is not null
        && Requirements.All(requirement => requirement.IsCompleted);

    // Assumption Q7: the later of the date funds cleared and the date the last requirement was completed.
    public DateOnly RequirementsMetOn
    {
        get
        {
            var lastRequirement = Requirements.Max(requirement => requirement.CompletedOn) ?? DateOnly.MinValue;
            var fundsCleared = FundsClearedOn ?? DateOnly.MinValue;

            return lastRequirement > fundsCleared ? lastRequirement : fundsCleared;
        }
    }

    public void MarkActivated(Guid planId)
    {
        PlanId = planId;
        Status = ApplicationStatus.Completed;
    }
}
