using Annuities.Domain.Common;
using Annuities.Domain.Products;
using Annuities.Domain.Quotation;
using Annuities.Domain.Remuneration;

namespace Annuities.Domain.Tests;

public class QuoteTests
{
    private static readonly Product Plan29 = new(
        "PLAN-29", "Income with Capital Preservation", 1, new DateOnly(2026, 1, 1),
        new CapitalPreservationPricing(), new CapitalPreservationCommission());

    private static readonly DateOnly QuoteDate = new(2026, 12, 1);

    [Fact]
    public void A_priced_quote_is_valid_for_seven_days_and_keeps_its_pricing()
    {
        var quote = Quote.CreatePriced(Plan29, "adviser-1", QuoteDate, 1_000_000, 0.02m, [new DateOnly(1961, 6, 15)], 65, Rates());

        quote.Status.ShouldBe(QuoteStatus.Valid);
        quote.ExpiryDate.ShouldBe(new DateOnly(2026, 12, 8));
        quote.ProductCode.ShouldBe("PLAN-29");
        quote.ProductVersion.ShouldBe(1);
        quote.RatesEffectiveFrom.ShouldBe(new DateOnly(2026, 1, 1));
        quote.Pricing.ShouldNotBeNull().GrossMonthlyIncome.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Two_lives_are_priced_as_joint_lives()
    {
        var quote = Quote.CreatePriced(
            Plan29, "adviser-1", QuoteDate, 1_000_000, 0, [new DateOnly(1961, 6, 15), new DateOnly(1963, 3, 10)], 65, Rates());

        quote.Lives.ShouldBe(LivesCovered.Joint);
        quote.Pricing!.CplcMonthlyPremium.ShouldBe(2_400); // joint rate 2.40 per R1,000
    }

    [Fact]
    public void A_special_quote_referral_has_no_automatic_pricing()
    {
        var quote = Quote.CreateReferredForSpecialQuote(Plan29, "adviser-1", QuoteDate, 25_000_000, 0, [new DateOnly(1961, 6, 15)]);

        quote.Status.ShouldBe(QuoteStatus.ReferredForSpecialQuote);
        quote.Pricing.ShouldBeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void A_quote_covers_one_or_two_lives(int numberOfLives)
    {
        var datesOfBirth = Enumerable.Repeat(new DateOnly(1961, 6, 15), numberOfLives).ToList();

        Should.Throw<BusinessRuleException>(() => Quote.CreatePriced(Plan29, "adviser-1", QuoteDate, 1_000_000, 0, datesOfBirth, 65, Rates()))
            .Code.ShouldBe("INVALID_NUMBER_OF_LIVES");
    }

    private static RateSet Rates() => CapitalPreservationPricingTests.Rates();
}

public class CapitalPreservationPricingTests
{
    private readonly CapitalPreservationPricing _pricing = new();

    [Fact]
    public void Prices_each_step_and_rounds_each_one()
    {
        var result = _pricing.Price(new PricingInput(1_000_000, 0.01725m, 65, LivesCovered.Single), Rates());

        result.AdviserFee.ShouldBe(17_250);
        result.NetInvestment.ShouldBe(982_750);
        result.SumAssured.ShouldBe(982_750);
        result.CplcMonthlyPremium.ShouldBe(3_046.53m); // 3,046.525 rounded up
        result.CplaPurchasePrice.ShouldBe(491_375.81m);
        result.IncomeAnnuityPurchasePrice.ShouldBe(491_374.19m);
        result.GrossMonthlyIncome.ShouldBe(2_972.81m);
    }

    [Fact]
    public void Net_investment_is_split_exactly_between_CPLA_and_Income_Annuity()
    {
        var result = _pricing.Price(new PricingInput(987_654.32m, 0.02m, 65, LivesCovered.Single), Rates());

        (result.CplaPurchasePrice + result.IncomeAnnuityPurchasePrice).ShouldBe(result.NetInvestment);
    }

    [Fact]
    public void Joint_lives_use_the_joint_rates()
    {
        var result = _pricing.Price(new PricingInput(1_000_000, 0, 65, LivesCovered.Joint), Rates());

        result.CplcMonthlyPremium.ShouldBe(2_400);
        result.GrossMonthlyIncome.ShouldBe(Money.Round(result.IncomeAnnuityPurchasePrice / 1000 * 5.80m));
    }

    // Appendix A6: an adviser fee of up to 2% may be deducted.
    [Fact]
    public void An_adviser_fee_of_exactly_two_percent_is_allowed()
    {
        var result = _pricing.Price(new PricingInput(1_000_000, 0.02m, 65, LivesCovered.Single), Rates());

        result.AdviserFee.ShouldBe(20_000);
        result.NetInvestment.ShouldBe(980_000);
    }

    // Appendix A1: the CPLA income is used only to pay the CPLC premium, so it must cover it to the cent.
    [Theory]
    [InlineData(1_000_000, 0.01725, "Single")]
    [InlineData(987_654.32, 0.02, "Single")]
    [InlineData(3_000_000, 0.015, "Joint")]
    public void The_CPLA_income_pays_the_CPLC_premium(decimal purchaseAmount, decimal feeRate, string lives)
    {
        var livesCovered = Enum.Parse<LivesCovered>(lives);
        var result = _pricing.Price(new PricingInput(purchaseAmount, feeRate, 65, livesCovered), Rates());

        var cplaIncome = Money.Round(result.CplaPurchasePrice / 1000 * Rates().CplaIncome.GetRate(65, livesCovered));

        cplaIncome.ShouldBe(result.CplcMonthlyPremium);
    }

    [Fact]
    public void Rejects_an_adviser_fee_above_two_percent()
    {
        var input = new PricingInput(1_000_000, 0.025m, 65, LivesCovered.Single);

        Should.Throw<BusinessRuleException>(() => _pricing.Price(input, Rates())).Code.ShouldBe("ADVISER_FEE_TOO_HIGH");
    }

    [Fact]
    public void A_missing_rate_fails_loudly()
    {
        Should.Throw<KeyNotFoundException>(() => _pricing.Price(new PricingInput(1_000_000, 0, 90, LivesCovered.Single), Rates()));
    }

    // Fictional rates per R1,000 for age next birthday 65. The brief gives no rates.
    internal static RateSet Rates()
    {
        return new RateSet(
            EffectiveFrom: new DateOnly(2026, 1, 1),
            CplcPremium: new RateTable("CPLC premium", new() { [(65, LivesCovered.Single)] = 3.10m, [(65, LivesCovered.Joint)] = 2.40m }),
            CplaIncome: new RateTable("CPLA income", new() { [(65, LivesCovered.Single)] = 6.20m, [(65, LivesCovered.Joint)] = 5.60m }),
            IncomeAnnuityIncome: new RateTable("Income Annuity income", new() { [(65, LivesCovered.Single)] = 6.05m, [(65, LivesCovered.Joint)] = 5.80m }));
    }
}
