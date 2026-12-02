using Annuities.Domain.Remuneration;

namespace Annuities.Domain.Tests;

public class CapitalPreservationCommissionTests
{
    private readonly CapitalPreservationCommission _commission = new();

    [Fact]
    public void Brief_example_premium_R4447_13_younger_life_age_next_birthday_65()
    {
        var result = _commission.Calculate(4_447.13m, 65);

        result.AnnualPremium.ShouldBe(51_142.00m);
        result.TermYears.ShouldBe(15);
        result.InitialCommission.ShouldBe(24_548.16m);
        result.SecondYearCommission.ShouldBe(8_182.72m);
    }

    [Theory]
    [InlineData(70, 12, 19_638.53, 6_546.18)]  // the minimum term of 12 years applies
    [InlineData(55, 25, 40_913.60, 13_637.87)] // 3.2% x 25 = 80%, so both formulas agree
    [InlineData(50, 30, 40_913.60, 13_637.87)] // n > 25 pays 80% of the annual premium
    public void Term_and_commission_by_age(int youngestAge, int expectedTerm, decimal expectedInitial, decimal expectedSecondYear)
    {
        var result = _commission.Calculate(4_447.13m, youngestAge);

        result.TermYears.ShouldBe(expectedTerm);
        result.InitialCommission.ShouldBe(expectedInitial);
        result.SecondYearCommission.ShouldBe(expectedSecondYear);
    }
}

public class NewBusinessProductionTests
{
    [Fact]
    public void Dif_is_1_2_percent_and_score_is_1_1_percent_of_the_purchase_amount()
    {
        NewBusinessProduction.Calculate(1_000_000).ShouldBe(new NewBusinessProduction(12_000, 11_000));
    }
}

public class PlanRemunerationTests
{
    [Fact]
    public void Commission_and_production_are_worked_out_for_the_plan()
    {
        var remuneration = PlanRemuneration.Calculate(
            Guid.NewGuid(), "adviser-1", new DateOnly(2027, 1, 1), 1_000_000, 4_447.13m, 65, new CapitalPreservationCommission());

        remuneration.Commission.InitialCommission.ShouldBe(24_548.16m);
        remuneration.Production.ShouldBe(new NewBusinessProduction(12_000, 11_000));
    }

    [Fact]
    public void Second_year_commission_is_due_on_the_first_anniversary()
    {
        var remuneration = PlanRemuneration.Calculate(
            Guid.NewGuid(), "adviser-1", new DateOnly(2027, 1, 1), 1_000_000, 4_447.13m, 65, new CapitalPreservationCommission());

        remuneration.SecondYearCommissionDueOn.ShouldBe(new DateOnly(2028, 1, 1));
    }
}
