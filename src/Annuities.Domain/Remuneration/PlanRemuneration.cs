namespace Annuities.Domain.Remuneration;

// What the adviser earns on one plan (appendix A6), worked out once when the plan is incepted.
public sealed class PlanRemuneration
{
    private PlanRemuneration()
    {
    }

    public Guid Id { get; private set; }

    public Guid PlanId { get; private set; }

    public string AdviserId { get; private set; } = "";

    public DateOnly InceptionDate { get; private set; }

    public CommissionResult Commission { get; private set; } = null!;

    public NewBusinessProduction Production { get; private set; } = null!;

    // Initial commission is earned at inception, second-year commission on the first anniversary (assumption R2).
    public DateOnly SecondYearCommissionDueOn => InceptionDate.AddYears(1);

    public static PlanRemuneration Calculate(
        Guid planId,
        string adviserId,
        DateOnly inceptionDate,
        decimal purchaseAmount,
        decimal monthlyLifeCoverPremium,
        int youngestAge,
        ICommissionCalculator commissionCalculator)
    {
        return new PlanRemuneration
        {
            Id = Guid.NewGuid(),
            PlanId = planId,
            AdviserId = adviserId,
            InceptionDate = inceptionDate,
            Commission = commissionCalculator.Calculate(monthlyLifeCoverPremium, youngestAge),
            Production = NewBusinessProduction.Calculate(purchaseAmount),
        };
    }
}
