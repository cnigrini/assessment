using Annuities.Application.Abstractions;
using Annuities.Domain.Payments;

namespace Annuities.Application.Payments;

// Sends one payment instruction to the bank and records what the bank said.
public sealed class DispatchPaymentHandler(
    IPaymentRepository payments,
    IPaymentGateway bank,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork)
{
    public async Task HandleAsync(string paymentReference)
    {
        var instruction = await payments.GetInstructionAsync(paymentReference)
            ?? throw new InvalidOperationException($"Payment {paymentReference} was not found.");

        // The same work message can arrive twice. Only a Queued payment is sent,
        // so a payment that was already sent, or may have been, is never sent again.
        if (instruction.Status != PaymentStatus.Queued)
        {
            return;
        }

        var submission = await bank.SubmitAsync(instruction);

        switch (submission.Outcome)
        {
            case SubmissionOutcome.Accepted:
                instruction.MarkSent();
                break;
            case SubmissionOutcome.Rejected:
                instruction.MarkRejected(submission.Reason ?? "Rejected by the bank");
                break;
            case SubmissionOutcome.TimedOut:
                instruction.MarkOutcomeUnknown();
                break;
        }

        auditLog.Record("PaymentDispatched", nameof(PaymentInstruction), instruction.Id, new { paymentReference, instruction.Status, instruction.FailureReason });
        await unitOfWork.SaveChangesAsync();
        BusinessMetrics.PaymentsReachedStatus(instruction.Status, 1);
    }
}
