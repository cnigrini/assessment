namespace Annuities.Domain.Payments;

// One monthly payment run (appendix A3) and its totals. There is only ever one run for a month.
public sealed class PaymentRun
{
    private PaymentRun()
    {
    }

    public Guid Id { get; private set; }

    public DateOnly DueMonth { get; private set; }

    public DateOnly PaymentDate { get; private set; }

    public DateOnly InstructionDate { get; private set; }

    public DateTimeOffset RunAt { get; private set; }

    public int InstructionCount { get; private set; }

    public decimal TotalGross { get; private set; }

    public decimal TotalTax { get; private set; }

    public decimal TotalNet { get; private set; }

    // Plans with income due this month but no bank account yet, so nothing could be paid.
    public int PlansWithoutBankAccount { get; private set; }

    public static PaymentRun Record(
        DateOnly dueMonth,
        PaymentDates dates,
        List<PaymentInstruction> instructions,
        int plansWithoutBankAccount,
        DateTimeOffset runAt)
    {
        return new PaymentRun
        {
            Id = Guid.NewGuid(),
            DueMonth = dueMonth,
            PaymentDate = dates.PaymentDate,
            InstructionDate = dates.InstructionDate,
            RunAt = runAt,
            InstructionCount = instructions.Count,
            TotalGross = instructions.Sum(instruction => instruction.GrossIncome),
            TotalTax = instructions.Sum(instruction => instruction.Tax.MonthlyTax),
            TotalNet = instructions.Sum(instruction => instruction.Tax.NetMonthlyIncome),
            PlansWithoutBankAccount = plansWithoutBankAccount,
        };
    }
}
