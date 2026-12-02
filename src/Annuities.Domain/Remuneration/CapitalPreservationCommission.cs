using Annuities.Domain.Common;

namespace Annuities.Domain.Remuneration;

// CPLC life cover commission for Plan 29 (appendix A6).
public sealed class CapitalPreservationCommission : ICommissionCalculator
{
    private const decimal AnnualPremiumFactor = 11.5m;
    private const int TermFromAge = 80;
    private const int MinimumTermYears = 12;
    private const int LongTermYears = 25;
    private const decimal RatePerYearOfTerm = 0.032m;
    private const decimal LongTermRate = 0.80m;

    public CommissionResult Calculate(decimal monthlyLifeCoverPremium, int youngestAge)
    {
        // Annual premium = monthly life cover premium x 11.5
        var annualPremium = Money.Round(monthlyLifeCoverPremium * AnnualPremiumFactor);

        // n = greater of (80 - age next birthday of the younger life) and 12 years
        var termYears = Math.Max(TermFromAge - youngestAge, MinimumTermYears);

        // Initial commission = 80% of the annual premium if n > 25, otherwise 3.2% x n x annual premium
        var rate = termYears > LongTermYears ? LongTermRate : RatePerYearOfTerm * termYears;
        var initialCommission = Money.Round(annualPremium * rate);

        // Second-year commission = one third of the initial commission
        var secondYearCommission = Money.Round(initialCommission / 3);

        return new CommissionResult(annualPremium, termYears, initialCommission, secondYearCommission);
    }
}
