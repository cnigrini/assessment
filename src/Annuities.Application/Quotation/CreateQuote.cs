using Annuities.Application.Abstractions;
using Annuities.Domain.Quotation;

namespace Annuities.Application.Quotation;

public sealed record CreateQuoteCommand(
    string ProductCode,
    decimal PurchaseAmount,
    decimal AdviserFeeRate,
    List<DateOnly> LivesDatesOfBirth);

public sealed class CreateQuoteHandler(
    QuotePricer pricer,
    IQuoteRepository quotes,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider time)
{
    public async Task<Quote> HandleAsync(CreateQuoteCommand command)
    {
        // A new quote uses the rates in force today.
        var quote = await pricer.PriceAsync(
            command.ProductCode, command.PurchaseAmount, command.AdviserFeeRate, command.LivesDatesOfBirth, currentUser.UserId, time.Today());

        quotes.Add(quote);
        auditLog.Record("QuoteCreated", nameof(Quote), quote.Id, new { quote.Status, quote.ProductVersion, quote.RatesEffectiveFrom, quote.Pricing });

        await unitOfWork.SaveChangesAsync();
        BusinessMetrics.QuoteCreated(quote.ProductCode, quote.Status);
        return quote;
    }
}
