using Annuities.Domain.Common;
using Annuities.Domain.Products;

namespace Annuities.Domain.Quotation;

public enum QuoteStatus
{
    Valid,
    ReferredForSpecialQuote,
    Accepted,
}

// A quote for a product. It keeps the full pricing and the date of the rates it used,
// so the figures can always be explained later, even after the rates change.
public sealed class Quote
{
    private const int ValidityDays = 7; // appendix A2: a quote is valid for seven calendar days

    private Quote()
    {
    }

    public Guid Id { get; private set; }

    public string ProductCode { get; private set; } = "";

    public int ProductVersion { get; private set; }

    public string AdviserId { get; private set; } = "";

    public DateOnly QuoteDate { get; private set; }

    public DateOnly ExpiryDate => QuoteDate.AddDays(ValidityDays);

    public decimal PurchaseAmount { get; private set; }

    public decimal AdviserFeeRate { get; private set; }

    public List<DateOnly> LivesDatesOfBirth { get; private set; } = [];

    public QuoteStatus Status { get; private set; }

    public DateOnly? RatesEffectiveFrom { get; private set; }

    public PricingResult? Pricing { get; private set; }

    public LivesCovered Lives => LivesDatesOfBirth.Count == 2 ? LivesCovered.Joint : LivesCovered.Single;

    // youngestAge is the age next birthday of the younger life at the expected inception date.
    public static Quote CreatePriced(
        Product product,
        string adviserId,
        DateOnly quoteDate,
        decimal purchaseAmount,
        decimal adviserFeeRate,
        List<DateOnly> livesDatesOfBirth,
        int youngestAge,
        RateSet rates)
    {
        var quote = Create(product, adviserId, quoteDate, purchaseAmount, adviserFeeRate, livesDatesOfBirth, QuoteStatus.Valid);

        quote.RatesEffectiveFrom = rates.EffectiveFrom;
        quote.Pricing = product.Pricing.Price(new PricingInput(purchaseAmount, adviserFeeRate, youngestAge, quote.Lives), rates);

        return quote;
    }

    // Appendix A2: amounts above R20,000,000 need a special quote, so no automatic pricing is done.
    public static Quote CreateReferredForSpecialQuote(
        Product product,
        string adviserId,
        DateOnly quoteDate,
        decimal purchaseAmount,
        decimal adviserFeeRate,
        List<DateOnly> livesDatesOfBirth)
    {
        return Create(product, adviserId, quoteDate, purchaseAmount, adviserFeeRate, livesDatesOfBirth, QuoteStatus.ReferredForSpecialQuote);
    }

    // The client accepts the quote when the application is captured.
    public void Accept(DateOnly today)
    {
        if (Status != QuoteStatus.Valid)
        {
            throw new BusinessRuleException("QUOTE_NOT_ACCEPTABLE", "Only a valid quote can be accepted.");
        }

        if (today > ExpiryDate)
        {
            throw new BusinessRuleException("QUOTE_EXPIRED", "The quote has expired.");
        }

        Status = QuoteStatus.Accepted;
    }

    private static Quote Create(
        Product product,
        string adviserId,
        DateOnly quoteDate,
        decimal purchaseAmount,
        decimal adviserFeeRate,
        List<DateOnly> livesDatesOfBirth,
        QuoteStatus status)
    {
        // Appendix A1: a policy covers a single life or joint lives.
        if (livesDatesOfBirth.Count is < 1 or > 2)
        {
            throw new BusinessRuleException("INVALID_NUMBER_OF_LIVES", "A quote covers one life or two joint lives.");
        }

        return new Quote
        {
            Id = Guid.NewGuid(),
            ProductCode = product.Code,
            ProductVersion = product.Version,
            AdviserId = adviserId,
            QuoteDate = quoteDate,
            PurchaseAmount = purchaseAmount,
            AdviserFeeRate = adviserFeeRate,
            LivesDatesOfBirth = livesDatesOfBirth,
            Status = status,
        };
    }
}
