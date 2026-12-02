using Annuities.Domain.Payments;

namespace Annuities.Application.Payments;

public interface IIncomeScheduleRepository
{
    void Add(IncomeSchedule schedule);

    Task<IncomeSchedule?> GetForPlanAsync(Guid planId);

    // Schedules with income due for the month: started by then, and not stopped before the payment date.
    Task<List<IncomeSchedule>> GetDueForAsync(DateOnly dueMonth, DateOnly paymentDate);
}

public interface IPaymentRepository
{
    void AddInstruction(PaymentInstruction instruction);

    Task<PaymentInstruction?> GetInstructionAsync(string paymentReference);

    Task<List<PaymentInstruction>> GetInstructionsForPlanAsync(Guid planId);

    void AddRun(PaymentRun run);

    Task<PaymentRun?> GetRunAsync(DateOnly dueMonth);
}
