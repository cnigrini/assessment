using Annuities.Domain.Common;

namespace Annuities.Domain.Payments;

// What Payments owes for one plan: the gross monthly income, from the first payment month,
// paid to the annuitant's bank account. Created when the plan is incepted.
public sealed class IncomeSchedule
{
    private IncomeSchedule()
    {
    }

    public Guid Id { get; private set; }

    public Guid PlanId { get; private set; }

    public string AdviserId { get; private set; } = "";

    public string AnnuitantName { get; private set; } = "";

    public DateOnly AnnuitantDateOfBirth { get; private set; }

    public decimal GrossMonthlyIncome { get; private set; }

    public DateOnly FirstPaymentMonth { get; private set; }

    public BankAccount? BankAccount { get; private set; }

    // Set when a death is notified. Nothing with a payment date after this date is paid.
    public DateOnly? PaymentsStopAfter { get; private set; }

    public static IncomeSchedule Create(
        Guid planId,
        string adviserId,
        DateOnly inceptionDate,
        decimal grossMonthlyIncome,
        string annuitantName,
        DateOnly annuitantDateOfBirth)
    {
        return new IncomeSchedule
        {
            Id = Guid.NewGuid(),
            PlanId = planId,
            AdviserId = adviserId,
            AnnuitantName = annuitantName,
            AnnuitantDateOfBirth = annuitantDateOfBirth,
            GrossMonthlyIncome = grossMonthlyIncome,

            // Assumption PY2: the first payment month is the inception month.
            FirstPaymentMonth = new DateOnly(inceptionDate.Year, inceptionDate.Month, 1),
        };
    }

    // Assumption Q6: the bank account is not an inception requirement, but it must be in place before the first payment.
    // Appendix A2: the bank account must be in the annuitant's name. Spacing and capitals are ignored.
    public void RecordBankAccount(BankAccount bankAccount)
    {
        if (NameKey(bankAccount.AccountHolder) != NameKey(AnnuitantName))
        {
            throw new BusinessRuleException("ACCOUNT_NOT_IN_ANNUITANTS_NAME", $"The bank account must be in the annuitant's name, {AnnuitantName}.");
        }

        BankAccount = bankAccount;
    }

    // Appendix A4: payments due after the date of death are stopped as soon as the death is notified.
    // Every death stops them, including the first death on a joint-life plan (assumption PY7).
    public void StopPaymentsAfter(DateOnly dateOfDeath)
    {
        PaymentsStopAfter = dateOfDeath;
    }

    public bool IsDueFor(DateOnly dueMonth, DateOnly paymentDate)
    {
        if (dueMonth < FirstPaymentMonth)
        {
            return false;
        }

        return PaymentsStopAfter is null || paymentDate <= PaymentsStopAfter;
    }

    private static string NameKey(string name)
    {
        return string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
    }
}
