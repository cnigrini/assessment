using Annuities.Domain.Common;

namespace Annuities.Domain.Payments;

public sealed record PaymentDates(DateOnly PaymentDate, DateOnly InstructionDate);

// Appendix A3: income is paid on the 25th, or the business day before if the 25th is not a business day.
// The payment instruction is sent to the bank two business days before the payment date.
public sealed class PaymentDateRule(BusinessCalendar calendar)
{
    private const int PaymentDay = 25;
    private const int InstructionLeadBusinessDays = 2;

    public PaymentDates For(int year, int month)
    {
        var paymentDate = calendar.OnOrBeforeBusinessDay(new DateOnly(year, month, PaymentDay));
        var instructionDate = calendar.SubtractBusinessDays(paymentDate, InstructionLeadBusinessDays);

        return new PaymentDates(paymentDate, instructionDate);
    }
}
