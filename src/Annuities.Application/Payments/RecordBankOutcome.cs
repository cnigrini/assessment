using Annuities.Application.Abstractions;
using Annuities.Domain.Payments;

namespace Annuities.Application.Payments;

// The bank's later answer for a payment it accepted: paid, or returned (for example a closed account).
public sealed record RecordBankOutcomeCommand(string PaymentReference, bool Paid, string? Reason);

public sealed class RecordBankOutcomeHandler(
    IPaymentRepository payments,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork)
{
    // Returns null if there is no payment with that reference.
    public async Task<PaymentInstruction?> HandleAsync(RecordBankOutcomeCommand command)
    {
        var instruction = await payments.GetInstructionAsync(command.PaymentReference);
        if (instruction is null)
        {
            return null;
        }

        if (command.Paid)
        {
            instruction.MarkPaid();
        }
        else
        {
            instruction.MarkReturned(command.Reason ?? "Returned by the bank");
        }

        auditLog.Record("BankOutcomeRecorded", nameof(PaymentInstruction), instruction.Id, new { command.PaymentReference, instruction.Status, instruction.FailureReason });
        await unitOfWork.SaveChangesAsync();
        BusinessMetrics.PaymentsReachedStatus(instruction.Status, 1);
        return instruction;
    }
}
