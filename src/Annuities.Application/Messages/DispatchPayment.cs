namespace Annuities.Application.Messages;

// Work for the payment dispatcher: send this payment instruction to the bank.
public sealed record DispatchPayment(string PaymentReference)
{
    public const string Queue = "payments.dispatch";
}
