using Annuities.Application.Abstractions;
using Annuities.Application.Messages;
using Annuities.Domain.Payments;

namespace Annuities.Application.Payments;

// Payments' reaction to life.death-notified (appendix A4): nothing due after the date of death is paid.
public sealed class StopPaymentsHandler(
    IIncomeScheduleRepository schedules,
    IPaymentRepository payments,
    IInbox inbox,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork)
{
    private const string Consumer = "payments";

    public async Task HandleAsync(Guid messageId, LifeDeathNotified message)
    {
        // The same message can arrive twice. If it was handled before, there is nothing more to do.
        if (await inbox.HasHandledAsync(messageId, Consumer))
        {
            return;
        }

        var schedule = await schedules.GetForPlanAsync(message.PlanId)
            ?? throw new InvalidOperationException($"Plan {message.PlanId} has no income schedule.");

        // No future payment run creates a payment after the date of death.
        schedule.StopPaymentsAfter(message.DateOfDeath);

        // Payments already created but not yet sent to the bank are stopped too.
        // A payment that was already sent cannot be recalled (recovering it is design only).
        var stopped = new List<string>();
        foreach (var instruction in await payments.GetInstructionsForPlanAsync(message.PlanId))
        {
            if (instruction.Status == PaymentStatus.Queued && instruction.PaymentDate > message.DateOfDeath)
            {
                instruction.Stop();
                stopped.Add(instruction.PaymentReference);
            }
        }

        inbox.MarkHandled(messageId, Consumer);
        auditLog.Record("PaymentsStopped", nameof(IncomeSchedule), schedule.Id, new { message.PlanId, message.DateOfDeath, StoppedPayments = stopped });

        await unitOfWork.SaveChangesAsync();
        BusinessMetrics.PaymentsReachedStatus(PaymentStatus.Stopped, stopped.Count);
    }
}
