using Annuities.Domain.Quotation;

namespace Annuities.Application.Quotation;

public interface IQuoteRepository
{
    void Add(Quote quote);

    Task<Quote?> GetAsync(Guid quoteId);
}
