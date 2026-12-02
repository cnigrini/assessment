namespace Annuities.Domain.Remuneration;

public sealed record CommissionResult(
    decimal AnnualPremium,
    int TermYears,
    decimal InitialCommission,
    decimal SecondYearCommission);

// Products pay commission differently, so each product has its own commission calculator.
public interface ICommissionCalculator
{
    CommissionResult Calculate(decimal monthlyLifeCoverPremium, int youngestAge);
}
