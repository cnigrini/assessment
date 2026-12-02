using Annuities.Domain.Quotation;
using Annuities.Domain.Remuneration;
using Annuities.Infrastructure.Products;

namespace Annuities.Infrastructure.Tests;

// Runs against the real files in /products, so a mistake in the configuration fails a test.
public class ProductCatalogueTests
{
    private static readonly string ProductsFolder = Path.Combine(AppContext.BaseDirectory, "products");

    private readonly ProductCatalogue _catalogue = new(ProductsFolder);

    [Fact]
    public void Loads_plan_29_with_its_pricing_model_and_commission_calculator()
    {
        var product = _catalogue.GetProduct("PLAN-29");

        product.Name.ShouldBe("Income with Capital Preservation");
        product.Pricing.ShouldBeOfType<CapitalPreservationPricing>();
        product.Commission.ShouldBeOfType<CapitalPreservationCommission>();
    }

    [Fact]
    public void Rates_cover_every_entry_age_for_single_and_joint_lives()
    {
        var rates = _catalogue.GetRates("PLAN-29", new DateOnly(2026, 12, 1));

        for (var age = 55; age <= 85; age++)
        {
            foreach (var lives in new[] { LivesCovered.Single, LivesCovered.Joint })
            {
                rates.CplcPremium.GetRate(age, lives).ShouldBeGreaterThan(0);
                rates.CplaIncome.GetRate(age, lives).ShouldBeGreaterThan(0);
                rates.IncomeAnnuityIncome.GetRate(age, lives).ShouldBeGreaterThan(0);
            }
        }
    }

    [Fact]
    public void Prices_a_quote_with_the_configured_rates()
    {
        var product = _catalogue.GetProduct("PLAN-29");
        var rates = _catalogue.GetRates("PLAN-29", new DateOnly(2026, 12, 1));

        var result = product.Pricing.Price(new PricingInput(1_000_000, 0.02m, 65, LivesCovered.Single), rates);

        result.GrossMonthlyIncome.ShouldBeGreaterThan(0);
        (result.CplaPurchasePrice + result.IncomeAnnuityPurchasePrice).ShouldBe(result.NetInvestment);
    }

    [Fact]
    public void There_are_no_rates_before_the_first_effective_date()
    {
        Should.Throw<InvalidOperationException>(() => _catalogue.GetRates("PLAN-29", new DateOnly(2025, 12, 31)));
    }

    [Fact]
    public void An_unknown_product_fails_loudly()
    {
        Should.Throw<KeyNotFoundException>(() => _catalogue.GetProduct("PLAN-99"));
    }
}
