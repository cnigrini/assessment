using Annuities.Domain.Quotation;

namespace Annuities.Api.Quotes;

public sealed record QuoteResponse(
    Guid Id,
    string ProductCode,
    int ProductVersion,
    string Status,
    DateOnly QuoteDate,
    DateOnly ExpiryDate,
    decimal PurchaseAmount,
    decimal AdviserFeeRate,
    string Lives,
    List<DateOnly> LivesDatesOfBirth,
    DateOnly? RatesEffectiveFrom,
    PricingResult? Pricing)
{
    public static QuoteResponse From(Quote quote)
    {
        return new QuoteResponse(
            quote.Id,
            quote.ProductCode,
            quote.ProductVersion,
            quote.Status.ToString(),
            quote.QuoteDate,
            quote.ExpiryDate,
            quote.PurchaseAmount,
            quote.AdviserFeeRate,
            quote.Lives.ToString(),
            quote.LivesDatesOfBirth,
            quote.RatesEffectiveFrom,
            quote.Pricing);
    }
}
