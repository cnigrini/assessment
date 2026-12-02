using Annuities.Application.Abstractions;
using Annuities.Domain.AnnuityAdministration;
using Annuities.Domain.Applications;
using Annuities.Domain.Payments;
using Annuities.Domain.Quotation;
using Annuities.Domain.Remuneration;
using Annuities.Domain.Servicing;
using Microsoft.EntityFrameworkCore;

namespace Annuities.Infrastructure.Persistence;

public sealed class AnnuitiesDbContext(DbContextOptions<AnnuitiesDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<Quote> Quotes => Set<Quote>();

    public DbSet<AnnuityApplication> Applications => Set<AnnuityApplication>();

    public DbSet<Plan> Plans => Set<Plan>();

    public DbSet<PlanRemuneration> Remunerations => Set<PlanRemuneration>();

    public DbSet<IncomeSchedule> IncomeSchedules => Set<IncomeSchedule>();

    public DbSet<PaymentInstruction> PaymentInstructions => Set<PaymentInstruction>();

    public DbSet<PaymentRun> PaymentRuns => Set<PaymentRun>();

    public DbSet<DeathNotification> DeathNotifications => Set<DeathNotification>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    Task IUnitOfWork.SaveChangesAsync() => SaveChangesAsync();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AnnuitiesDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Amounts are stored as exact decimals to the cent, never as floating point.
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }
}
