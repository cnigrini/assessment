using Annuities.Application.Payments;
using Annuities.Domain.Payments;
using Microsoft.EntityFrameworkCore;

namespace Annuities.Infrastructure.Persistence;

public sealed class IncomeScheduleRepository(AnnuitiesDbContext db) : IIncomeScheduleRepository
{
    public void Add(IncomeSchedule schedule)
    {
        db.IncomeSchedules.Add(schedule);
    }

    public Task<IncomeSchedule?> GetForPlanAsync(Guid planId)
    {
        return db.IncomeSchedules.SingleOrDefaultAsync(schedule => schedule.PlanId == planId);
    }

    // The same rule as IncomeSchedule.IsDueFor, written as a database query.
    public Task<List<IncomeSchedule>> GetDueForAsync(DateOnly dueMonth, DateOnly paymentDate)
    {
        return db.IncomeSchedules
            .Where(schedule => schedule.FirstPaymentMonth <= dueMonth)
            .Where(schedule => schedule.PaymentsStopAfter == null || paymentDate <= schedule.PaymentsStopAfter)
            .ToListAsync();
    }
}

public sealed class PaymentRepository(AnnuitiesDbContext db) : IPaymentRepository
{
    public void AddInstruction(PaymentInstruction instruction)
    {
        db.PaymentInstructions.Add(instruction);
    }

    public Task<PaymentInstruction?> GetInstructionAsync(string paymentReference)
    {
        return db.PaymentInstructions.SingleOrDefaultAsync(instruction => instruction.PaymentReference == paymentReference);
    }

    public Task<List<PaymentInstruction>> GetInstructionsForPlanAsync(Guid planId)
    {
        return db.PaymentInstructions
            .Where(instruction => instruction.PlanId == planId)
            .OrderBy(instruction => instruction.DueMonth)
            .ToListAsync();
    }

    public void AddRun(PaymentRun run)
    {
        db.PaymentRuns.Add(run);
    }

    public Task<PaymentRun?> GetRunAsync(DateOnly dueMonth)
    {
        return db.PaymentRuns.SingleOrDefaultAsync(run => run.DueMonth == dueMonth);
    }
}
