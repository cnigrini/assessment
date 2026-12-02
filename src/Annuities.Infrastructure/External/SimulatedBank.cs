using System.Collections.Concurrent;
using Annuities.Application.Payments;
using Annuities.Domain.Payments;

namespace Annuities.Infrastructure.External;

// Stands in for the bank. The last four digits of the account number choose the answer,
// so every outcome can be shown and tested:
//   0000  rejected (account closed)
//   9999  no answer in time
//   8888  bank unavailable
//   any other number is accepted
public sealed class SimulatedBank : IPaymentGateway
{
    // Every instruction the bank has received, by payment reference.
    public ConcurrentDictionary<string, int> Received { get; } = new();

    public Task<PaymentSubmission> SubmitAsync(PaymentInstruction instruction)
    {
        var accountNumber = instruction.BankAccount.AccountNumber;

        if (accountNumber.EndsWith("8888"))
        {
            throw new HttpRequestException("The bank is unavailable.");
        }

        Received.AddOrUpdate(instruction.PaymentReference, 1, (_, count) => count + 1);

        if (accountNumber.EndsWith("0000"))
        {
            return Task.FromResult(new PaymentSubmission(SubmissionOutcome.Rejected, "Account closed"));
        }

        if (accountNumber.EndsWith("9999"))
        {
            return Task.FromResult(new PaymentSubmission(SubmissionOutcome.TimedOut));
        }

        return Task.FromResult(new PaymentSubmission(SubmissionOutcome.Accepted));
    }
}
