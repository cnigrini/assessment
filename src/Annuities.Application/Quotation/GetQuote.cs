using Annuities.Application.Abstractions;
using Annuities.Domain.Quotation;

namespace Annuities.Application.Quotation;

public sealed class GetQuoteHandler(IQuoteRepository quotes, ICurrentUser currentUser)
{
    // Advisers may only see their own quotes. Another adviser's quote is treated as not found,
    // so the API does not reveal that it exists.
    public async Task<Quote?> HandleAsync(Guid quoteId)
    {
        var quote = await quotes.GetAsync(quoteId);

        if (quote is null || (currentUser.IsAdviser && quote.AdviserId != currentUser.UserId))
        {
            return null;
        }

        return quote;
    }
}
