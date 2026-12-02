using Annuities.Domain.Payments;

namespace Annuities.Application.Payments;

public enum SubmissionOutcome
{
    Accepted,
    Rejected,
    TimedOut,
}

public sealed record PaymentSubmission(SubmissionOutcome Outcome, string? Reason = null);

// The bank. If it cannot be reached at all, SubmitAsync throws and the dispatch is retried.
public interface IPaymentGateway
{
    Task<PaymentSubmission> SubmitAsync(PaymentInstruction instruction);
}
