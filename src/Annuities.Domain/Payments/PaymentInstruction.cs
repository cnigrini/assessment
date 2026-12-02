using Annuities.Domain.Common;

namespace Annuities.Domain.Payments;

public enum PaymentStatus
{
    Queued,         // created by the payment run, waiting to be sent to the bank
    Sent,           // the bank accepted the instruction
    Paid,           // the bank confirmed the payment
    Failed,         // the bank rejected or returned the payment
    OutcomeUnknown, // the bank did not answer in time, so it may or may not have the instruction
    Stopped,        // stopped before it was sent, because a death was notified
}

// One month's income payment for one plan, with the tax worked out as in appendix A5.
public sealed class PaymentInstruction
{
    private PaymentInstruction()
    {
    }

    public Guid Id { get; private set; }

    // Sent to the bank with the instruction. It identifies the payment in every later answer from the bank.
    public string PaymentReference { get; private set; } = "";

    public Guid PlanId { get; private set; }

    public DateOnly DueMonth { get; private set; }

    public DateOnly PaymentDate { get; private set; }

    public DateOnly InstructionDate { get; private set; }

    public BankAccount BankAccount { get; private set; } = null!;

    public decimal GrossIncome { get; private set; }

    // Assumption T1: the age last birthday on the payment date decides the rebates.
    public int AgeOnPaymentDate { get; private set; }

    public IncomeTaxResult Tax { get; private set; } = null!;

    public PaymentStatus Status { get; private set; }

    public string? FailureReason { get; private set; }

    public static PaymentInstruction Create(IncomeSchedule schedule, DateOnly dueMonth, PaymentDates dates, TaxTables taxTables)
    {
        var bankAccount = schedule.BankAccount
            ?? throw new BusinessRuleException("NO_BANK_ACCOUNT", "Income can only be paid once a bank account is recorded.");

        var age = AgeCalculator.AgeLastBirthday(schedule.AnnuitantDateOfBirth, dates.PaymentDate);
        var id = Guid.NewGuid();

        return new PaymentInstruction
        {
            Id = id,
            PaymentReference = $"PMT-{dueMonth:yyyyMM}-{id.ToString("N")[..8].ToUpperInvariant()}",
            PlanId = schedule.PlanId,
            DueMonth = dueMonth,
            PaymentDate = dates.PaymentDate,
            InstructionDate = dates.InstructionDate,
            BankAccount = bankAccount,
            GrossIncome = schedule.GrossMonthlyIncome,
            AgeOnPaymentDate = age,
            Tax = IncomeTaxCalculator.MonthlyTax(schedule.GrossMonthlyIncome, age, taxTables),
            Status = PaymentStatus.Queued,
        };
    }

    public void MarkSent()
    {
        ChangeStatus(from: PaymentStatus.Queued, to: PaymentStatus.Sent);
    }

    public void MarkRejected(string reason)
    {
        ChangeStatus(from: PaymentStatus.Queued, to: PaymentStatus.Failed);
        FailureReason = reason;
    }

    // Assumption PY8: a timeout is not a failure. The bank may have the instruction,
    // so it is never sent again automatically.
    public void MarkOutcomeUnknown()
    {
        ChangeStatus(from: PaymentStatus.Queued, to: PaymentStatus.OutcomeUnknown);
    }

    // A Queued payment has not gone to the bank yet, so it can still be stopped.
    // Once it is Sent it can no longer be recalled.
    public void Stop()
    {
        ChangeStatus(from: PaymentStatus.Queued, to: PaymentStatus.Stopped);
    }

    public void MarkPaid()
    {
        ChangeStatus(from: PaymentStatus.Sent, to: PaymentStatus.Paid);
    }

    public void MarkReturned(string reason)
    {
        ChangeStatus(from: PaymentStatus.Sent, to: PaymentStatus.Failed);
        FailureReason = reason;
    }

    private void ChangeStatus(PaymentStatus from, PaymentStatus to)
    {
        if (Status != from)
        {
            throw new BusinessRuleException("INVALID_PAYMENT_STATUS", $"A {Status} payment cannot become {to}.");
        }

        Status = to;
    }
}
