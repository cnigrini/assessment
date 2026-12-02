using Annuities.Application.Quotation;
using Annuities.Domain.Quotation;
using Microsoft.EntityFrameworkCore;

namespace Annuities.Infrastructure.Persistence;

public sealed class QuoteRepository(AnnuitiesDbContext db) : IQuoteRepository
{
    public void Add(Quote quote)
    {
        db.Quotes.Add(quote);
    }

    public Task<Quote?> GetAsync(Guid quoteId)
    {
        return db.Quotes.SingleOrDefaultAsync(quote => quote.Id == quoteId);
    }
}
