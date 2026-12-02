using Annuities.Domain.AnnuityAdministration;
using Annuities.Domain.Applications;
using Annuities.Domain.Common;

namespace Annuities.Domain.Tests;

public class PlanTests
{
    private static readonly Person Jane = new("Jane Doe", "6106155000080", new DateOnly(1961, 6, 15));
    private static readonly Person Peter = new("Peter van Wyk", "5802105123081", new DateOnly(1958, 2, 10));
    private static readonly Person Anna = new("Anna van Wyk", "6209010456082", new DateOnly(1962, 9, 1));

    // The database does not keep the order of the lives, so the first life is recorded explicitly.
    [Fact]
    public void The_first_life_stays_first_even_if_the_lives_come_back_in_another_order()
    {
        var quote = TestQuotes.Priced([Peter.DateOfBirth, Anna.DateOfBirth]);
        var application = AnnuityApplication.Capture(quote, [Peter, Anna], []);
        application.Lives.Reverse();

        var plan = Plan.Activate(application, quote, new DateOnly(2027, 1, 1));
        plan.Lives.Reverse();

        application.FirstLife.ShouldBe(Peter);
        plan.FirstLife.ShouldBe(Peter);
        plan.LivesInOrder.ShouldBe([Peter, Anna]);
    }

    [Fact]
    public void A_plan_has_three_related_policies_that_start_on_the_same_date()
    {
        var quote = TestQuotes.Priced([Jane.DateOfBirth]);
        var application = AnnuityApplication.Capture(quote, [Jane], ["TAX_NUMBER"]);
        application.RecordTaxNumber("0123456789", new DateOnly(2026, 12, 3));
        application.RecordFundsCleared(new DateOnly(2026, 12, 4));

        var plan = Plan.Activate(application, quote, new DateOnly(2027, 1, 1));

        plan.Status.ShouldBe(PlanStatus.InForce);
        plan.ScheduleIssuedOn.ShouldBe(new DateOnly(2026, 12, 4));
        plan.InceptionDate.ShouldBe(new DateOnly(2027, 1, 1));
        plan.SumAssured.ShouldBe(quote.Pricing!.SumAssured);
        plan.TaxNumber.ShouldBe("0123456789");
        plan.Covers.Select(cover => cover.Type).ShouldBe(
            [CoverType.IncomeAnnuity, CoverType.CapitalPreservationLifeAnnuity, CoverType.CapitalPreservationLifeCover]);
    }

    [Fact]
    public void The_annuity_pays_the_quoted_income_and_the_CPLA_income_pays_the_life_cover_premium()
    {
        var quote = TestQuotes.Priced([Jane.DateOfBirth]);
        var plan = Plan.Activate(AnnuityApplication.Capture(quote, [Jane], []), quote, new DateOnly(2027, 1, 1));

        plan.Covers.Single(cover => cover.Type == CoverType.IncomeAnnuity).MonthlyAmount.ShouldBe(quote.Pricing!.GrossMonthlyIncome);
        plan.Covers.Single(cover => cover.Type == CoverType.CapitalPreservationLifeAnnuity).MonthlyAmount.ShouldBe(quote.Pricing.CplcMonthlyPremium);
        plan.Covers.Single(cover => cover.Type == CoverType.CapitalPreservationLifeCover).MonthlyAmount.ShouldBe(quote.Pricing.CplcMonthlyPremium);
    }
}
