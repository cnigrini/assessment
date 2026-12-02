using Annuities.Application.Abstractions;
using Annuities.Application.Messages;
using Annuities.Domain.Common;
using Annuities.Domain.Payments;

namespace Annuities.Application.Payments;

// The monthly payment run. It only creates the instructions and queues them for dispatch.
// It never talks to the bank, so a bank outage cannot stop or corrupt the run.
public sealed class StartPaymentRunHandler(
    IIncomeScheduleRepository schedules,
    IPaymentRepository payments,
    TaxTables taxTables,
    BusinessCalendar calendar,
    IOutbox outbox,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    TimeProvider time)
{
    public async Task<PaymentRun> HandleAsync(int year, int month)
    {
        var dueMonth = new DateOnly(year, month, 1);

        // A month is only ever run once. Starting it again returns the run that already happened.
        var existingRun = await payments.GetRunAsync(dueMonth);
        if (existingRun is not null)
        {
            return existingRun;
        }

        var dates = new PaymentDateRule(calendar).For(year, month);
        var instructions = new List<PaymentInstruction>();
        var plansWithoutBankAccount = 0;

        foreach (var schedule in await schedules.GetDueForAsync(dueMonth, dates.PaymentDate))
        {
            if (schedule.BankAccount is null)
            {
                plansWithoutBankAccount++;
                continue;
            }

            var instruction = PaymentInstruction.Create(schedule, dueMonth, dates, taxTables);
            instructions.Add(instruction);
            payments.AddInstruction(instruction);
            outbox.SendWork(DispatchPayment.Queue, new DispatchPayment(instruction.PaymentReference));
        }

        var run = PaymentRun.Record(dueMonth, dates, instructions, plansWithoutBankAccount, time.GetUtcNow());
        payments.AddRun(run);
        auditLog.Record("PaymentRunCompleted", nameof(PaymentRun), run.Id, new { run.DueMonth, run.InstructionCount, run.TotalGross, run.TotalTax, run.TotalNet, run.PlansWithoutBankAccount });

        // Everything is saved in one transaction: the run, every instruction and every dispatch message.
        await unitOfWork.SaveChangesAsync();
        BusinessMetrics.PaymentRunCompleted(run);
        return run;
    }
}
