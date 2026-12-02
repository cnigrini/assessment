using Annuities.Application.Abstractions;
using Annuities.Application.Applications;
using Annuities.Application.Messages;
using Annuities.Application.Payments;
using Annuities.Application.Quotation;
using Annuities.Application.Servicing;
using Annuities.Domain.AnnuityAdministration;
using Annuities.Domain.Common;
using Annuities.Domain.Payments;

namespace Annuities.Application.Tests;

public class ServicingTests
{
    private static readonly Person Jane = new("Jane Doe", "6106155000080", new DateOnly(1961, 6, 15));
    private static readonly BankAccount Account = new("Jane Doe", "1234567890", "250655");

    [Fact]
    public async Task A_death_notification_publishes_life_death_notified()
    {
        var platform = new TestPlatform(new DateOnly(2026, 12, 1));
        var plan = await ActivePlan(platform);
        platform.Time.SetToday(new DateOnly(2027, 3, 12));

        await platform.NotifyDeath().HandleAsync(new NotifyDeathCommand(plan.Id, Jane.IdNumber, new DateOnly(2027, 3, 10), "Spouse", "Call centre"));

        var (type, message) = platform.Outbox.Events.Last();
        type.ShouldBe("life.death-notified");
        message.ShouldBe(new LifeDeathNotified(plan.Id, Jane.IdNumber, new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 12)));
        platform.AuditLog.Actions.ShouldContain("DeathNotified");
    }

    [Fact]
    public async Task A_death_is_only_notified_once()
    {
        var platform = new TestPlatform(new DateOnly(2026, 12, 1));
        var plan = await ActivePlan(platform);
        var command = new NotifyDeathCommand(plan.Id, Jane.IdNumber, new DateOnly(2026, 12, 1), "Spouse", "Email");
        await platform.NotifyDeath().HandleAsync(command);

        var error = await Should.ThrowAsync<BusinessRuleException>(() => platform.NotifyDeath().HandleAsync(command));

        error.Code.ShouldBe("DEATH_ALREADY_NOTIFIED");
    }

    [Fact]
    public async Task Payments_due_after_the_date_of_death_are_stopped_and_not_created_again()
    {
        // January is sent and February is queued, then a death on 10 February is notified.
        var platform = new TestPlatform(new DateOnly(2027, 1, 21));
        var planId = await IncomeWithBankAccount(platform);
        await platform.StartPaymentRun().HandleAsync(2027, 1);
        await platform.DispatchPayment().HandleAsync(platform.Payments.Instructions[0].PaymentReference);
        await platform.StartPaymentRun().HandleAsync(2027, 2);

        await platform.StopPayments().HandleAsync(Guid.NewGuid(), new LifeDeathNotified(planId, Jane.IdNumber, new DateOnly(2027, 2, 10), new DateOnly(2027, 2, 12)));
        await platform.StartPaymentRun().HandleAsync(2027, 3);

        platform.Payments.Instructions.Select(instruction => (instruction.DueMonth.Month, instruction.Status)).ShouldBe(
        [
            (1, PaymentStatus.Sent),     // paid before the date of death, so it is not touched
            (2, PaymentStatus.Stopped),  // due on 25 February, after the date of death
        ]);
        platform.Schedules.Schedules.Single().PaymentsStopAfter.ShouldBe(new DateOnly(2027, 2, 10));
    }

    [Fact]
    public async Task A_stopped_payment_is_not_sent_if_its_dispatch_message_arrives_later()
    {
        var platform = new TestPlatform(new DateOnly(2027, 1, 21));
        var planId = await IncomeWithBankAccount(platform);
        await platform.StartPaymentRun().HandleAsync(2027, 1);

        await platform.StopPayments().HandleAsync(Guid.NewGuid(), new LifeDeathNotified(planId, Jane.IdNumber, new DateOnly(2027, 1, 20), new DateOnly(2027, 1, 21)));
        await platform.DispatchPayment().HandleAsync(platform.Payments.Instructions[0].PaymentReference);

        platform.Bank.Submissions.ShouldBe(0);
        platform.Payments.Instructions[0].Status.ShouldBe(PaymentStatus.Stopped);
    }

    private static async Task<Plan> ActivePlan(TestPlatform platform)
    {
        var quote = await platform.CreateQuote().HandleAsync(new CreateQuoteCommand("PLAN-29", 1_000_000, 0.02m, [Jane.DateOfBirth]));
        var application = (await platform.CaptureApplication().HandleAsync(new CaptureApplicationCommand(quote.Id, Jane.IdNumber, [Jane])))!;

        await platform.CompleteEveryRequirement(application);

        await platform.RecordFundsCleared().HandleAsync(application.Id, platform.Time.Today());
        return platform.Plans.Plans.Single();
    }

    private static async Task<Guid> IncomeWithBankAccount(TestPlatform platform)
    {
        var incepted = new PolicyIncepted(
            Guid.NewGuid(), "PLAN-29", "adviser-1", new DateOnly(2027, 1, 1),
            PurchaseAmount: 5_000_000, CplcMonthlyPremium: 10_000, GrossMonthlyIncome: 30_000,
            YoungestAgeAtInception: 66, AnnuitantDateOfBirth: Jane.DateOfBirth, AnnuitantName: Jane.FullName);

        await platform.CreateIncomeSchedule().HandleAsync(Guid.NewGuid(), incepted);
        await platform.RecordBankAccount().HandleAsync(incepted.PlanId, Account);
        return incepted.PlanId;
    }
}
