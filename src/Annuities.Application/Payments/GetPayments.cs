using Annuities.Application.Abstractions;
using Annuities.Domain.Payments;

namespace Annuities.Application.Payments;

public sealed record PlanPayments(IncomeSchedule Schedule, List<PaymentInstruction> Instructions);

public sealed class GetPlanPaymentsHandler(
    IIncomeScheduleRepository schedules,
    IPaymentRepository payments,
    ICurrentUser currentUser)
{
    // Advisers may only see their own plans' payments. Another adviser's are treated as not found.
    // They are also not found until the Worker has handled policy.incepted for the plan.
    public async Task<PlanPayments?> HandleAsync(Guid planId)
    {
        var schedule = await schedules.GetForPlanAsync(planId);

        if (schedule is null || (currentUser.IsAdviser && schedule.AdviserId != currentUser.UserId))
        {
            return null;
        }

        return new PlanPayments(schedule, await payments.GetInstructionsForPlanAsync(planId));
    }
}

public sealed class GetPaymentRunHandler(IPaymentRepository payments)
{
    public Task<PaymentRun?> HandleAsync(int year, int month)
    {
        return payments.GetRunAsync(new DateOnly(year, month, 1));
    }
}
