using Annuities.Application.Abstractions;
using Annuities.Application.Messages;
using Annuities.Domain.Payments;

namespace Annuities.Application.Payments;

// Payments' reaction to policy.incepted: set up the monthly income for the plan.
public sealed class CreateIncomeScheduleHandler(
    IIncomeScheduleRepository schedules,
    IInbox inbox,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork)
{
    private const string Consumer = "payments";

    public async Task HandleAsync(Guid messageId, PolicyIncepted message)
    {
        // The same message can arrive twice. If it was handled before, there is nothing more to do.
        if (await inbox.HasHandledAsync(messageId, Consumer))
        {
            return;
        }

        var schedule = IncomeSchedule.Create(
            message.PlanId,
            message.AdviserId,
            message.InceptionDate,
            message.GrossMonthlyIncome,
            message.AnnuitantName,
            message.AnnuitantDateOfBirth);

        schedules.Add(schedule);
        inbox.MarkHandled(messageId, Consumer);
        auditLog.Record("IncomeScheduleCreated", nameof(IncomeSchedule), schedule.Id, new { message.PlanId, schedule.GrossMonthlyIncome, schedule.FirstPaymentMonth });

        await unitOfWork.SaveChangesAsync();
    }
}
