using Annuities.Domain.Products;
using Annuities.Domain.Quotation;
using Annuities.Domain.Remuneration;

namespace Annuities.Domain.Tests;

public static class TestQuotes
{
    public static readonly Product Plan29 = new(
        "PLAN-29", "Income with Capital Preservation", 1, new DateOnly(2026, 1, 1),
        new CapitalPreservationPricing(), new CapitalPreservationCommission());

    // A R1,000,000 quote dated 1 December 2026, priced with the age-65 test rates.
    public static Quote Priced(List<DateOnly> livesDatesOfBirth)
    {
        return Quote.CreatePriced(Plan29, "adviser-1", new DateOnly(2026, 12, 1), 1_000_000, 0, livesDatesOfBirth, 65, CapitalPreservationPricingTests.Rates());
    }
}
