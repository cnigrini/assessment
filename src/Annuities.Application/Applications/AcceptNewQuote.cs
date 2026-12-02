using Annuities.Application.Abstractions;
using Annuities.Application.Quotation;
using Annuities.Domain.Applications;
using Annuities.Domain.Common;

namespace Annuities.Application.Applications;

public sealed class AcceptNewQuoteHandler(
    IApplicationRepository applications,
    IQuoteRepository quotes,
    PlanActivation planActivation,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider time)
{
    // Returns null if the application does not exist or belongs to another adviser.
    public async Task<AnnuityApplication?> HandleAsync(Guid applicationId)
    {
        var application = await applications.GetAsync(applicationId);
        if (application is null || application.AdviserId != currentUser.UserId)
        {
            return null;
        }

        var newQuote = application.NewQuoteId is { } newQuoteId ? await quotes.GetAsync(newQuoteId) : null;
        if (newQuote is null)
        {
            throw new BusinessRuleException("NO_NEW_QUOTE", "There is no new quote to accept.");
        }

        var today = time.Today();
        newQuote.Accept(today);
        application.AcceptNewQuote(today);
        auditLog.Record("NewQuoteAccepted", nameof(AnnuityApplication), application.Id, new { QuoteId = newQuote.Id });

        await planActivation.ActivateIfReadyAsync(application);

        await unitOfWork.SaveChangesAsync();
        return application;
    }
}
