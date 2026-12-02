using Annuities.Domain.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Annuities.Infrastructure.Persistence;

public sealed class IncomeScheduleConfiguration : IEntityTypeConfiguration<IncomeSchedule>
{
    public void Configure(EntityTypeBuilder<IncomeSchedule> builder)
    {
        builder.ToTable("IncomeSchedules");
        builder.Property(schedule => schedule.AdviserId).HasMaxLength(100);
        builder.Property(schedule => schedule.AnnuitantName).HasMaxLength(200);
        builder.HasIndex(schedule => schedule.PlanId).IsUnique();
        builder.OwnsOne(schedule => schedule.BankAccount);
    }
}

public sealed class PaymentInstructionConfiguration : IEntityTypeConfiguration<PaymentInstruction>
{
    public void Configure(EntityTypeBuilder<PaymentInstruction> builder)
    {
        builder.ToTable("PaymentInstructions");
        builder.Property(instruction => instruction.PaymentReference).HasMaxLength(50);
        builder.Property(instruction => instruction.Status).HasConversion<string>().HasMaxLength(50);
        builder.Property(instruction => instruction.FailureReason).HasMaxLength(200);
        builder.HasIndex(instruction => instruction.PaymentReference).IsUnique();

        // A plan is paid at most once for a month.
        builder.HasIndex(instruction => new { instruction.PlanId, instruction.DueMonth }).IsUnique();

        builder.OwnsOne(instruction => instruction.BankAccount);
        builder.OwnsOne(instruction => instruction.Tax);

        // The dispatcher and a death notification can change the same payment at the same moment.
        // PostgreSQL's row version (xmin) makes whichever saves second fail instead of overwriting the first,
        // and its message is retried with the latest status.
        builder.Property<uint>("Version").IsRowVersion();
    }
}

public sealed class PaymentRunConfiguration : IEntityTypeConfiguration<PaymentRun>
{
    public void Configure(EntityTypeBuilder<PaymentRun> builder)
    {
        builder.ToTable("PaymentRuns");

        // Only one run per month, even if two are started at the same moment.
        builder.HasIndex(run => run.DueMonth).IsUnique();
    }
}
