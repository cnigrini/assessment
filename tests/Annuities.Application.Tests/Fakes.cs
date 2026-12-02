using Annuities.Application.Abstractions;
using Annuities.Application.AnnuityAdministration;
using Annuities.Application.Applications;
using Annuities.Application.Quotation;
using Annuities.Application.Payments;
using Annuities.Application.Remuneration;
using Annuities.Application.Servicing;
using Annuities.Domain.AnnuityAdministration;
using Annuities.Domain.Applications;
using Annuities.Domain.Payments;
using Annuities.Domain.Products;
using Annuities.Domain.Quotation;
using Annuities.Domain.Remuneration;
using Annuities.Domain.Servicing;

namespace Annuities.Application.Tests;

// Simple in-memory stand-ins for the ports, so the use cases can be tested without files or a database.

public sealed class FakeProductCatalogue : IProductCatalogue
{
    public static readonly Product Plan29 = new(
        "PLAN-29", "Income with Capital Preservation", 1, new DateOnly(2026, 1, 1),
        new CapitalPreservationPricing(), new CapitalPreservationCommission());

    public DateOnly? LastRatesDate { get; private set; }

    public Product GetProduct(string productCode) => Plan29;

    public RateSet GetRates(string productCode, DateOnly onDate)
    {
        LastRatesDate = onDate;

        return new RateSet(
            new DateOnly(2026, 1, 1),
            RateTable("CPLC premium", 3.10m),
            RateTable("CPLA income", 6.20m),
            RateTable("Income Annuity income", 6.05m));
    }

    // The same fictional rate for every age, single and joint.
    private static RateTable RateTable(string name, decimal rate)
    {
        var rates = new Dictionary<(int Age, LivesCovered Lives), decimal>();
        for (var age = 50; age <= 90; age++)
        {
            rates[(age, LivesCovered.Single)] = rate;
            rates[(age, LivesCovered.Joint)] = rate;
        }

        return new RateTable(name, rates);
    }
}

// Passes every rule except those listed in FailingRules, and remembers the last facts it was given.
public sealed class FakeEligibilityEvaluator : IEligibilityEvaluator
{
    private static readonly Dictionary<string, string[]> RulesByWorkflow = new()
    {
        [Workflows.QuoteEligibility] = ["AGE_OUT_OF_RANGE", "BELOW_MINIMUM_PURCHASE", "SPECIAL_QUOTE_REQUIRED"],
        [Workflows.ApplicationValidation] = ["OWNER_MUST_BE_FIRST_LIFE"],
        [Workflows.OnboardingRequirements] = ["IDENTITY_VERIFICATION", "TAX_NUMBER"],
    };

    public List<string> FailingRules { get; } = [];

    public object? LastFacts { get; private set; }

    public Task<IReadOnlyList<RuleOutcome>> EvaluateAsync(string productCode, string workflow, object facts)
    {
        LastFacts = facts;

        IReadOnlyList<RuleOutcome> outcomes = RulesByWorkflow[workflow]
            .Select(rule => new RuleOutcome(rule, !FailingRules.Contains(rule), $"{rule} failed"))
            .ToList();

        return Task.FromResult(outcomes);
    }
}

public sealed class InMemoryQuoteRepository : IQuoteRepository
{
    public List<Quote> Quotes { get; } = [];

    public void Add(Quote quote) => Quotes.Add(quote);

    public Task<Quote?> GetAsync(Guid quoteId) => Task.FromResult(Quotes.SingleOrDefault(quote => quote.Id == quoteId));
}

public sealed class InMemoryApplicationRepository : IApplicationRepository
{
    public List<AnnuityApplication> Applications { get; } = [];

    public void Add(AnnuityApplication application) => Applications.Add(application);

    public Task<List<AnnuityApplication>> ListInProgressAsync(string? adviserId) =>
        Task.FromResult(Applications
            .Where(application => application.Status != ApplicationStatus.Completed)
            .Where(application => adviserId == null || application.AdviserId == adviserId)
            .ToList());

    public Task<AnnuityApplication?> GetAsync(Guid applicationId) =>
        Task.FromResult(Applications.SingleOrDefault(application => application.Id == applicationId));
}

public sealed class InMemoryPlanRepository : IPlanRepository
{
    public List<Plan> Plans { get; } = [];

    public void Add(Plan plan) => Plans.Add(plan);

    public Task<Plan?> GetAsync(Guid planId) => Task.FromResult(Plans.SingleOrDefault(plan => plan.Id == planId));

    public Task<List<Plan>> ListAsync(string? adviserId) =>
        Task.FromResult(Plans.Where(plan => adviserId == null || plan.AdviserId == adviserId).ToList());
}

public sealed class FakeAuditLog : IAuditLog
{
    public List<string> Actions { get; } = [];

    public void Record(string action, string recordType, Guid recordId, object details) => Actions.Add(action);
}

public sealed class InMemoryRemunerationRepository : IRemunerationRepository
{
    public List<PlanRemuneration> Remunerations { get; } = [];

    public void Add(PlanRemuneration remuneration) => Remunerations.Add(remuneration);

    public Task<PlanRemuneration?> GetForPlanAsync(Guid planId) =>
        Task.FromResult(Remunerations.SingleOrDefault(remuneration => remuneration.PlanId == planId));
}

public sealed class InMemoryDeathNotificationRepository : IDeathNotificationRepository
{
    public List<DeathNotification> Notifications { get; } = [];

    public void Add(DeathNotification notification) => Notifications.Add(notification);

    public Task<bool> ExistsAsync(Guid planId, string personIdNumber) =>
        Task.FromResult(Notifications.Any(notification => notification.PlanId == planId && notification.PersonIdNumber == personIdNumber));
}

public sealed class FakeOutbox : IOutbox
{
    public List<(string Type, object Message)> Events { get; } = [];

    public List<(string Queue, object Message)> Work { get; } = [];

    public void PublishEvent(string eventType, object message) => Events.Add((eventType, message));

    public void SendWork(string queue, object message) => Work.Add((queue, message));
}

public sealed class InMemoryIncomeScheduleRepository : IIncomeScheduleRepository
{
    public List<IncomeSchedule> Schedules { get; } = [];

    public void Add(IncomeSchedule schedule) => Schedules.Add(schedule);

    public Task<IncomeSchedule?> GetForPlanAsync(Guid planId) =>
        Task.FromResult(Schedules.SingleOrDefault(schedule => schedule.PlanId == planId));

    public Task<List<IncomeSchedule>> GetDueForAsync(DateOnly dueMonth, DateOnly paymentDate) =>
        Task.FromResult(Schedules.Where(schedule => schedule.IsDueFor(dueMonth, paymentDate)).ToList());
}

public sealed class InMemoryPaymentRepository : IPaymentRepository
{
    public List<PaymentInstruction> Instructions { get; } = [];

    public List<PaymentRun> Runs { get; } = [];

    public void AddInstruction(PaymentInstruction instruction) => Instructions.Add(instruction);

    public Task<PaymentInstruction?> GetInstructionAsync(string paymentReference) =>
        Task.FromResult(Instructions.SingleOrDefault(instruction => instruction.PaymentReference == paymentReference));

    public Task<List<PaymentInstruction>> GetInstructionsForPlanAsync(Guid planId) =>
        Task.FromResult(Instructions.Where(instruction => instruction.PlanId == planId).ToList());

    public void AddRun(PaymentRun run) => Runs.Add(run);

    public Task<PaymentRun?> GetRunAsync(DateOnly dueMonth) =>
        Task.FromResult(Runs.SingleOrDefault(run => run.DueMonth == dueMonth));
}

// Answers every submission with the given outcome and counts what it receives.
public sealed class FakePaymentGateway : IPaymentGateway
{
    public SubmissionOutcome Outcome { get; set; } = SubmissionOutcome.Accepted;

    public bool Unavailable { get; set; }

    public int Submissions { get; private set; }

    public Task<PaymentSubmission> SubmitAsync(PaymentInstruction instruction)
    {
        if (Unavailable)
        {
            throw new HttpRequestException("The bank is unavailable.");
        }

        Submissions++;
        return Task.FromResult(new PaymentSubmission(Outcome, Outcome == SubmissionOutcome.Rejected ? "Account closed" : null));
    }
}

public sealed class FakeInbox : IInbox
{
    public HashSet<(Guid MessageId, string Consumer)> Handled { get; } = [];

    public Task<bool> HasHandledAsync(Guid messageId, string consumer) => Task.FromResult(Handled.Contains((messageId, consumer)));

    public void MarkHandled(Guid messageId, string consumer) => Handled.Add((messageId, consumer));
}

public sealed class FakeUnitOfWork : IUnitOfWork
{
    public int Saves { get; private set; }

    public Task SaveChangesAsync()
    {
        Saves++;
        return Task.CompletedTask;
    }
}

public sealed class FakeCurrentUser(string userId, bool isAdviser) : ICurrentUser
{
    public string UserId { get; } = userId;

    public bool IsAdviser { get; } = isAdviser;
}

// A clock fixed at midnight on the given date.
public sealed class FixedTimeProvider(DateOnly today) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(today.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    // Moves the clock on, for tests where time passes.
    public void SetToday(DateOnly date) => today = date;
}
