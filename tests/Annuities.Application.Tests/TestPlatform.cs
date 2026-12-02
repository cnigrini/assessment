using Annuities.Application.AnnuityAdministration;
using Annuities.Application.Applications;
using Annuities.Application.Payments;
using Annuities.Application.Quotation;
using Annuities.Application.Remuneration;
using Annuities.Application.Servicing;
using Annuities.Domain.Applications;
using Annuities.Domain.Common;
using Annuities.Domain.Payments;

namespace Annuities.Application.Tests;

// Wires the use cases to the in-memory fakes, with the clock fixed on the given date.
public sealed class TestPlatform(DateOnly today)
{
    public readonly FakeProductCatalogue Catalogue = new();
    public readonly FakeEligibilityEvaluator Eligibility = new();
    public readonly InMemoryQuoteRepository Quotes = new();
    public readonly InMemoryApplicationRepository Applications = new();
    public readonly InMemoryPlanRepository Plans = new();
    public readonly InMemoryRemunerationRepository Remunerations = new();
    public readonly InMemoryIncomeScheduleRepository Schedules = new();
    public readonly InMemoryPaymentRepository Payments = new();
    public readonly FakePaymentGateway Bank = new();
    public readonly InMemoryDeathNotificationRepository DeathNotifications = new();
    public readonly FakeOutbox Outbox = new();
    public readonly FakeInbox Inbox = new();
    public readonly FakeAuditLog AuditLog = new();
    public readonly FakeUnitOfWork UnitOfWork = new();
    public readonly BusinessCalendar Calendar = new([new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 26), new DateOnly(2027, 1, 1)]);
    public readonly FixedTimeProvider Time = new(today);

    // The tax table and rebates from appendix A5.
    public readonly TaxTables TaxTables = new(
        [
            new TaxBand(0, 0, 0.18m),
            new TaxBand(250_000, 45_000, 0.26m),
            new TaxBand(400_000, 84_000, 0.31m),
            new TaxBand(550_000, 130_500, 0.36m),
            new TaxBand(750_000, 202_500, 0.40m),
        ],
        PrimaryRebate: 17_000,
        SecondaryRebate: 9_500,
        TertiaryRebate: 3_200);

    public FakeCurrentUser User { get; set; } = new("adviser-1", isAdviser: true);

    public QuotePricer Pricer() => new(Catalogue, Eligibility, Calendar, Time);

    public CreateQuoteHandler CreateQuote() => new(Pricer(), Quotes, AuditLog, UnitOfWork, User, Time);

    public GetQuoteHandler GetQuote() => new(Quotes, User);

    public CaptureApplicationHandler CaptureApplication() => new(Quotes, Applications, Eligibility, AuditLog, UnitOfWork, User, Time);

    public CompleteRequirementHandler CompleteRequirement() => new(Applications, Activation(), AuditLog, UnitOfWork, Time);

    public RecordFundsClearedHandler RecordFundsCleared() => new(Applications, Quotes, Pricer(), Activation(), AuditLog, UnitOfWork);

    public AcceptNewQuoteHandler AcceptNewQuote() => new(Applications, Quotes, Activation(), AuditLog, UnitOfWork, User, Time);

    public RecordRemunerationHandler RecordRemuneration() => new(Catalogue, Remunerations, Inbox, AuditLog, UnitOfWork);

    public GetRemunerationHandler GetRemuneration() => new(Remunerations, User);

    public CreateIncomeScheduleHandler CreateIncomeSchedule() => new(Schedules, Inbox, AuditLog, UnitOfWork);

    public RecordBankAccountHandler RecordBankAccount() => new(Schedules, AuditLog, UnitOfWork);

    public StartPaymentRunHandler StartPaymentRun() => new(Schedules, Payments, TaxTables, Calendar, Outbox, AuditLog, UnitOfWork, Time);

    public DispatchPaymentHandler DispatchPayment() => new(Payments, Bank, AuditLog, UnitOfWork);

    public RecordBankOutcomeHandler RecordBankOutcome() => new(Payments, AuditLog, UnitOfWork);

    public GetPlanPaymentsHandler GetPlanPayments() => new(Schedules, Payments, User);

    public ListApplicationsInProgressHandler ListApplicationsInProgress() => new(Applications, User);

    public ListPlansHandler ListPlans() => new(Plans, User);

    public NotifyDeathHandler NotifyDeath() => new(Plans, DeathNotifications, Outbox, AuditLog, UnitOfWork, Time);

    public StopPaymentsHandler StopPayments() => new(Schedules, Payments, Inbox, AuditLog, UnitOfWork);

    public RecordTaxNumberHandler RecordTaxNumber() => new(Applications, Activation(), AuditLog, UnitOfWork, Time);

    // Completes the whole checklist: the tax number is recorded, every other requirement is ticked off.
    public async Task CompleteEveryRequirement(AnnuityApplication application)
    {
        foreach (var requirement in application.Requirements.ToList())
        {
            if (requirement.Type == "TAX_NUMBER")
            {
                await RecordTaxNumber().HandleAsync(application.Id, "0123456789");
            }
            else
            {
                await CompleteRequirement().HandleAsync(application.Id, requirement.Id);
            }
        }
    }

    private PlanActivation Activation() => new(Quotes, Plans, Eligibility, Outbox, AuditLog, Calendar);
}
