using Annuities.Domain.Common;

namespace Annuities.Domain.Quotation;

// Pricing for Plan 29, Income with Capital Preservation.
public sealed class CapitalPreservationPricing : IPricingModel
{
    private const decimal MaxAdviserFeeRate = 0.02m;

    public PricingResult Price(PricingInput input, RateSet rates)
    {
        if (input.AdviserFeeRate > MaxAdviserFeeRate)
        {
            throw new BusinessRuleException("ADVISER_FEE_TOO_HIGH", "The adviser fee may not be more than 2% of the purchase amount.");
        }

        // 1. The adviser fee is deducted from the purchase amount.
        var adviserFee = Money.Round(input.PurchaseAmount * input.AdviserFeeRate);
        var netInvestment = input.PurchaseAmount - adviserFee;

        // 2. The capital that is preserved is paid out as the life cover sum assured.
        var sumAssured = netInvestment;

        // 3. The monthly life cover (CPLC) premium, from a rate per R1,000 of sum assured.
        var cplcPremium = Money.Round(sumAssured / 1000 * rates.CplcPremium.GetRate(input.Age, input.Lives));

        // 4. Part of the money buys the CPLA, whose monthly income pays the CPLC premium.
        var cplaPurchasePrice = Money.Round(cplcPremium * 1000 / rates.CplaIncome.GetRate(input.Age, input.Lives));

        // 5. What is left buys the Income Annuity, which pays the client's monthly income.
        var incomeAnnuityPurchasePrice = netInvestment - cplaPurchasePrice;
        var grossMonthlyIncome = Money.Round(incomeAnnuityPurchasePrice / 1000 * rates.IncomeAnnuityIncome.GetRate(input.Age, input.Lives));

        return new PricingResult(
            adviserFee,
            netInvestment,
            sumAssured,
            cplcPremium,
            cplaPurchasePrice,
            incomeAnnuityPurchasePrice,
            grossMonthlyIncome);
    }
}
