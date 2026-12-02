using Annuities.Application.Abstractions;
using Annuities.Application.Quotation;
using Annuities.Domain.Applications;

namespace Annuities.Application.Applications;

public sealed class RecordFundsClearedHandler(
    IApplicationRepository applications,
    IQuoteRepository quotes,
    QuotePricer pricer,
    PlanActivation planActivation,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork)
{
    // Returns null if the application does not exist.
    public async Task<AnnuityApplication?> HandleAsync(Guid applicationId, DateOnly clearedOn)
    {
        var application = await applications.GetAsync(applicationId);
        if (application is null)
        {
            return null;
        }

        var quote = await quotes.GetAsync(application.QuoteId)
            ?? throw new InvalidOperationException($"Quote {application.QuoteId} was not found.");

        application.RecordFundsCleared(clearedOn);
        auditLog.Record("FundsCleared", nameof(AnnuityApplication), application.Id, new { clearedOn });

        // Appendix A2: funds received after the quote expired need a new quote, using the rates on the date the funds cleared.
        if (clearedOn > quote.ExpiryDate)
        {
            var newQuote = await pricer.PriceAsync(
                quote.ProductCode, quote.PurchaseAmount, quote.AdviserFeeRate, quote.LivesDatesOfBirth, quote.AdviserId, clearedOn);

            quotes.Add(newQuote);
            application.RequireNewQuote(newQuote.Id);
            auditLog.Record("NewQuoteRequired", nameof(AnnuityApplication), application.Id, new { NewQuoteId = newQuote.Id, newQuote.Pricing });
        }

        await planActivation.ActivateIfReadyAsync(application);

        await unitOfWork.SaveChangesAsync();
        return application;
    }
}
