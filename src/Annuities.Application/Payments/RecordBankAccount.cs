using Annuities.Application.Abstractions;
using Annuities.Domain.Payments;

namespace Annuities.Application.Payments;

public sealed class RecordBankAccountHandler(
    IIncomeScheduleRepository schedules,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork)
{
    // Returns null if the plan has no income schedule yet.
    public async Task<IncomeSchedule?> HandleAsync(Guid planId, BankAccount bankAccount)
    {
        var schedule = await schedules.GetForPlanAsync(planId);
        if (schedule is null)
        {
            return null;
        }

        schedule.RecordBankAccount(bankAccount);

        // The account details are personal information, so they are not copied into the audit trail.
        auditLog.Record("BankAccountRecorded", nameof(IncomeSchedule), schedule.Id, new { planId });

        await unitOfWork.SaveChangesAsync();
        return schedule;
    }
}
