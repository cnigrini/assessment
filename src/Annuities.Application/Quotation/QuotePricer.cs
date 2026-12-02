using Annuities.Application.Abstractions;
using Annuities.Domain.Applications;
using Annuities.Domain.Common;
using Annuities.Domain.Quotation;

namespace Annuities.Application.Quotation;

// Checks a product's quote eligibility rules and prices the quote. Used for a new quote, and for the
// new quote that is needed when funds clear after a quote has expired.
public sealed class QuotePricer(IProductCatalogue catalogue, IEligibilityEvaluator eligibility, BusinessCalendar calendar, TimeProvider time)
{
    private const string SpecialQuoteRequired = "SPECIAL_QUOTE_REQUIRED";

    public async Task<Quote> PriceAsync(
        string productCode,
        decimal purchaseAmount,
        decimal adviserFeeRate,
        List<DateOnly> livesDatesOfBirth,
        string adviserId,
        DateOnly ratesDate)
    {
        var product = catalogue.GetProduct(productCode);
        var today = time.Today();

        // Ages are checked at the expected inception date, as if all requirements were met today (assumption AG2).
        var expectedInception = new InceptionDateRule(calendar).InceptionDate(today);
        var ages = livesDatesOfBirth
            .Select(dateOfBirth => AgeCalculator.AgeNextBirthday(dateOfBirth, expectedInception))
            .ToList();

        var facts = new QuoteFacts(ages.Min(), ages.Max(), purchaseAmount);
        var outcomes = await eligibility.EvaluateAsync(product.Code, Workflows.QuoteEligibility, facts);
        var failedRules = outcomes.Where(outcome => !outcome.Passed).ToList();

        if (failedRules.Count == 0)
        {
            var rates = catalogue.GetRates(product.Code, ratesDate);
            return Quote.CreatePriced(product, adviserId, today, purchaseAmount, adviserFeeRate, livesDatesOfBirth, ages.Min(), rates);
        }

        if (failedRules.All(rule => rule.RuleName == SpecialQuoteRequired))
        {
            return Quote.CreateReferredForSpecialQuote(product, adviserId, today, purchaseAmount, adviserFeeRate, livesDatesOfBirth);
        }

        throw new NotEligibleException(failedRules.Where(rule => rule.RuleName != SpecialQuoteRequired).ToList());
    }
}
