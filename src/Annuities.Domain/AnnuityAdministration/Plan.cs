using Annuities.Domain.Applications;
using Annuities.Domain.Common;
using Annuities.Domain.Quotation;

namespace Annuities.Domain.AnnuityAdministration;

public enum CoverType
{
    IncomeAnnuity,
    CapitalPreservationLifeAnnuity,
    CapitalPreservationLifeCover,
}

public enum PlanStatus
{
    InForce,
}

// One of the three related policies in the plan, each with its own policy number (appendix A1).
// MonthlyAmount is the income for the annuities and the premium for the life cover.
public sealed record Cover(CoverType Type, string PolicyNumber, decimal MonthlyAmount);

// The three related policies that start on the same date: Income Annuity, CPLA and CPLC (appendix A1).
public sealed class Plan
{
    private Plan()
    {
    }

    public Guid Id { get; private set; }

    public Guid ApplicationId { get; private set; }

    public Guid QuoteId { get; private set; }

    public string AdviserId { get; private set; } = "";

    public string ProductCode { get; private set; } = "";

    public int ProductVersion { get; private set; }

    public List<Person> Lives { get; private set; } = [];

    // The first life is the policy owner for compulsory money and the annuitant (assumption PY1).
    // It is recorded explicitly, because the database does not keep the order of the lives.
    public string FirstLifeIdNumber { get; private set; } = "";

    public Person FirstLife => Lives.First(life => life.IdNumber == FirstLifeIdNumber);

    // The lives with the first life first, for showing them in the right order.
    public List<Person> LivesInOrder => [FirstLife, .. Lives.Where(life => life.IdNumber != FirstLifeIdNumber)];

    // The annuitant's tax number, from the application.
    public string? TaxNumber { get; private set; }

    public decimal SumAssured { get; private set; }

    public DateOnly ScheduleIssuedOn { get; private set; }

    public DateOnly InceptionDate { get; private set; }

    public PlanStatus Status { get; private set; }

    public List<Cover> Covers { get; private set; } = [];

    public static Plan Activate(AnnuityApplication application, Quote quote, DateOnly inceptionDate)
    {
        var pricing = quote.Pricing
            ?? throw new BusinessRuleException("QUOTE_NOT_PRICED", "A plan can only be activated from a priced quote.");

        var id = Guid.NewGuid();
        var number = id.ToString("N")[..8].ToUpperInvariant();

        return new Plan
        {
            Id = id,
            ApplicationId = application.Id,
            QuoteId = quote.Id,
            AdviserId = application.AdviserId,
            ProductCode = quote.ProductCode,
            ProductVersion = quote.ProductVersion,
            Lives = application.Lives.Select(life => life with { }).ToList(),
            FirstLifeIdNumber = application.FirstLifeIdNumber,
            TaxNumber = application.TaxNumber,
            SumAssured = pricing.SumAssured,
            ScheduleIssuedOn = application.RequirementsMetOn,
            InceptionDate = inceptionDate,
            Status = PlanStatus.InForce,
            Covers =
            [
                new Cover(CoverType.IncomeAnnuity, $"IA-{number}", pricing.GrossMonthlyIncome),
                new Cover(CoverType.CapitalPreservationLifeAnnuity, $"CPLA-{number}", pricing.CplcMonthlyPremium),
                new Cover(CoverType.CapitalPreservationLifeCover, $"CPLC-{number}", pricing.CplcMonthlyPremium),
            ],
        };
    }
}
