using Annuities.Domain.Common;

namespace Annuities.Domain.Payments;

// Each step of the calculation, as in the monthly tax example in appendix A5.
public sealed record IncomeTaxResult(
    decimal AnnualIncome,
    decimal AnnualTax,
    decimal Rebates,
    decimal MonthlyTax,
    decimal NetMonthlyIncome);

public static class IncomeTaxCalculator
{
    // Appendix A5: monthly tax = [annual tax on (monthly income x 12) - rebates] / 12, never below nil.
    // Compulsory money: the full gross monthly income is taxable.
    public static IncomeTaxResult MonthlyTax(decimal grossMonthlyIncome, int age, TaxTables tables)
    {
        var annualIncome = Money.Round(grossMonthlyIncome * 12);
        var annualTax = tables.AnnualTaxOn(annualIncome);
        var rebates = tables.RebatesFor(age);
        var monthlyTax = Money.Round(Math.Max(0, annualTax - rebates) / 12);

        return new IncomeTaxResult(annualIncome, annualTax, rebates, monthlyTax, grossMonthlyIncome - monthlyTax);
    }
}
