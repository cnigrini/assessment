using Annuities.Application.Payments;
using Annuities.Domain.Payments;

namespace Annuities.Api.Payments;

public sealed record IncomeScheduleResponse(
    Guid PlanId,
    string AnnuitantName,
    decimal GrossMonthlyIncome,
    DateOnly FirstPaymentMonth,
    bool HasBankAccount,
    DateOnly? PaymentsStopAfter)
{
    public static IncomeScheduleResponse From(IncomeSchedule schedule)
    {
        return new IncomeScheduleResponse(
            schedule.PlanId, schedule.AnnuitantName, schedule.GrossMonthlyIncome, schedule.FirstPaymentMonth, schedule.BankAccount is not null, schedule.PaymentsStopAfter);
    }
}

// The real status of each payment: a Queued payment has not been paid.
public sealed record PaymentResponse(
    string PaymentReference,
    DateOnly DueMonth,
    DateOnly PaymentDate,
    DateOnly InstructionDate,
    int AgeOnPaymentDate,
    decimal GrossIncome,
    decimal Tax,
    decimal NetIncome,
    IncomeTaxResult TaxCalculation,
    string Status,
    string? FailureReason)
{
    public static PaymentResponse From(PaymentInstruction instruction)
    {
        return new PaymentResponse(
            instruction.PaymentReference,
            instruction.DueMonth,
            instruction.PaymentDate,
            instruction.InstructionDate,
            instruction.AgeOnPaymentDate,
            instruction.GrossIncome,
            instruction.Tax.MonthlyTax,
            instruction.Tax.NetMonthlyIncome,
            instruction.Tax,
            instruction.Status.ToString(),
            instruction.FailureReason);
    }
}

public sealed record PlanPaymentsResponse(IncomeScheduleResponse Schedule, List<PaymentResponse> Payments)
{
    public static PlanPaymentsResponse From(PlanPayments payments)
    {
        return new PlanPaymentsResponse(
            IncomeScheduleResponse.From(payments.Schedule),
            payments.Instructions.Select(PaymentResponse.From).ToList());
    }
}

public sealed record PaymentRunResponse(
    DateOnly DueMonth,
    DateOnly PaymentDate,
    DateOnly InstructionDate,
    DateTimeOffset RunAt,
    int InstructionCount,
    decimal TotalGross,
    decimal TotalTax,
    decimal TotalNet,
    int PlansWithoutBankAccount,
    bool StartedNow)
{
    // startedNow is false when the month had already been run, so nothing new was created.
    public static PaymentRunResponse From(PaymentRun run, bool startedNow)
    {
        return new PaymentRunResponse(
            run.DueMonth,
            run.PaymentDate,
            run.InstructionDate,
            run.RunAt,
            run.InstructionCount,
            run.TotalGross,
            run.TotalTax,
            run.TotalNet,
            run.PlansWithoutBankAccount,
            startedNow);
    }
}
