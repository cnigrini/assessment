using Annuities.Domain.Common;

namespace Annuities.Domain.Payments;

// One row of the annual tax table: income above Threshold is taxed at BaseTax plus Rate on the part above Threshold.
public sealed record TaxBand(decimal Threshold, decimal BaseTax, decimal Rate);

// The annual income tax table and rebates from appendix A5. Bands must be in ascending order.
public sealed record TaxTables(
    IReadOnlyList<TaxBand> Bands,
    decimal PrimaryRebate,
    decimal SecondaryRebate,
    decimal TertiaryRebate)
{
    public decimal AnnualTaxOn(decimal annualIncome)
    {
        // Start at the highest band and find the first one the income is above.
        for (var i = Bands.Count - 1; i >= 0; i--)
        {
            var band = Bands[i];
            if (annualIncome > band.Threshold)
            {
                return band.BaseTax + Money.Round((annualIncome - band.Threshold) * band.Rate);
            }
        }

        return 0;
    }

    // Everyone gets the primary rebate, plus the secondary rebate from age 65 and the tertiary from age 75.
    public decimal RebatesFor(int age)
    {
        var rebates = PrimaryRebate;

        if (age >= 65)
        {
            rebates += SecondaryRebate;
        }

        if (age >= 75)
        {
            rebates += TertiaryRebate;
        }

        return rebates;
    }
}
