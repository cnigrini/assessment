using Annuities.Application.Messages;
using Annuities.Application.Payments;
using Annuities.Domain.Common;
using Annuities.Domain.Payments;

namespace Annuities.Application.Tests;

public class PaymentsTests
{
    // The brief's tax example: R30,000 a month, annuitant aged 66 on the payment date.
    private static readonly DateOnly AnnuitantDateOfBirth = new(1960, 6, 15);
    private static readonly BankAccount Account = new("Jane Doe", "1234567890", "250655");

    [Fact]
    public async Task Policy_incepted_sets_up_income_from_the_inception_month()
    {
        var platform = new TestPlatform(new DateOnly(2026, 12, 3));
        var message = Incepted(new DateOnly(2027, 1, 1));

        await platform.CreateIncomeSchedule().HandleAsync(Guid.NewGuid(), message);

        var schedule = platform.Schedules.Schedules.ShouldHaveSingleItem();
        schedule.PlanId.ShouldBe(message.PlanId);
        schedule.GrossMonthlyIncome.ShouldBe(30_000);
        schedule.FirstPaymentMonth.ShouldBe(new DateOnly(2027, 1, 1));
        schedule.BankAccount.ShouldBeNull();
    }

    [Fact]
    public async Task The_same_policy_incepted_message_twice_sets_up_one_schedule()
    {
        var platform = new TestPlatform(new DateOnly(2026, 12, 3));
        var messageId = Guid.NewGuid();
        var message = Incepted(new DateOnly(2027, 1, 1));

        await platform.CreateIncomeSchedule().HandleAsync(messageId, message);
        await platform.CreateIncomeSchedule().HandleAsync(messageId, message);

        platform.Schedules.Schedules.Count.ShouldBe(1);
    }

    [Fact]
    public async Task The_run_taxes_each_payment_and_queues_it_for_dispatch()
    {
        var platform = new TestPlatform(new DateOnly(2027, 1, 21));
        var planId = await IncomeWithBankAccount(platform, new DateOnly(2027, 1, 1));

        var run = await platform.StartPaymentRun().HandleAsync(2027, 1);

        var instruction = platform.Payments.Instructions.ShouldHaveSingleItem();
        instruction.PlanId.ShouldBe(planId);
        instruction.PaymentDate.ShouldBe(new DateOnly(2027, 1, 25));
        instruction.InstructionDate.ShouldBe(new DateOnly(2027, 1, 21));
        instruction.AgeOnPaymentDate.ShouldBe(66);
        instruction.Tax.MonthlyTax.ShouldBe(3_925);
        instruction.Tax.NetMonthlyIncome.ShouldBe(26_075);
        instruction.Status.ShouldBe(PaymentStatus.Queued);

        var (queue, work) = platform.Outbox.Work.ShouldHaveSingleItem();
        queue.ShouldBe(DispatchPayment.Queue);
        work.ShouldBe(new DispatchPayment(instruction.PaymentReference));

        run.InstructionCount.ShouldBe(1);
        run.TotalGross.ShouldBe(30_000);
        run.TotalTax.ShouldBe(3_925);
        run.TotalNet.ShouldBe(26_075);
        platform.UnitOfWork.Saves.ShouldBe(3); // schedule, bank account, run
    }

    [Fact]
    public async Task A_plan_without_a_bank_account_is_counted_but_not_paid()
    {
        var platform = new TestPlatform(new DateOnly(2027, 1, 21));
        await platform.CreateIncomeSchedule().HandleAsync(Guid.NewGuid(), Incepted(new DateOnly(2027, 1, 1)));

        var run = await platform.StartPaymentRun().HandleAsync(2027, 1);

        platform.Payments.Instructions.ShouldBeEmpty();
        run.PlansWithoutBankAccount.ShouldBe(1);
    }

    [Fact]
    public async Task A_plan_is_not_paid_before_its_first_payment_month()
    {
        var platform = new TestPlatform(new DateOnly(2027, 1, 21));
        await IncomeWithBankAccount(platform, new DateOnly(2027, 2, 1));

        var run = await platform.StartPaymentRun().HandleAsync(2027, 1);

        run.InstructionCount.ShouldBe(0);
        run.PlansWithoutBankAccount.ShouldBe(0);
    }

    [Fact]
    public async Task Starting_a_month_again_returns_the_first_run_and_creates_nothing()
    {
        var platform = new TestPlatform(new DateOnly(2027, 1, 21));
        await IncomeWithBankAccount(platform, new DateOnly(2027, 1, 1));

        var first = await platform.StartPaymentRun().HandleAsync(2027, 1);
        var second = await platform.StartPaymentRun().HandleAsync(2027, 1);

        second.ShouldBeSameAs(first);
        platform.Payments.Instructions.Count.ShouldBe(1);
        platform.Outbox.Work.Count.ShouldBe(1);
    }

    [Theory]
    [InlineData(SubmissionOutcome.Accepted, PaymentStatus.Sent)]
    [InlineData(SubmissionOutcome.Rejected, PaymentStatus.Failed)]
    [InlineData(SubmissionOutcome.TimedOut, PaymentStatus.OutcomeUnknown)]
    public async Task Dispatch_records_what_the_bank_said(SubmissionOutcome outcome, PaymentStatus expected)
    {
        var platform = new TestPlatform(new DateOnly(2027, 1, 21));
        var instruction = await QueuedPayment(platform);
        platform.Bank.Outcome = outcome;

        await platform.DispatchPayment().HandleAsync(instruction.PaymentReference);

        instruction.Status.ShouldBe(expected);
    }

    [Theory]
    [InlineData(SubmissionOutcome.Accepted)]
    [InlineData(SubmissionOutcome.TimedOut)]
    public async Task A_dispatch_message_delivered_twice_sends_the_payment_once(SubmissionOutcome outcome)
    {
        var platform = new TestPlatform(new DateOnly(2027, 1, 21));
        var instruction = await QueuedPayment(platform);
        platform.Bank.Outcome = outcome;

        await platform.DispatchPayment().HandleAsync(instruction.PaymentReference);
        await platform.DispatchPayment().HandleAsync(instruction.PaymentReference);

        platform.Bank.Submissions.ShouldBe(1);
    }

    [Fact]
    public async Task When_the_bank_is_unavailable_the_payment_stays_queued_and_the_dispatch_is_retried()
    {
        var platform = new TestPlatform(new DateOnly(2027, 1, 21));
        var instruction = await QueuedPayment(platform);
        var savesBefore = platform.UnitOfWork.Saves;
        platform.Bank.Unavailable = true;

        // The error reaches the queue consumer, which puts the message back on the queue.
        await Should.ThrowAsync<HttpRequestException>(() => platform.DispatchPayment().HandleAsync(instruction.PaymentReference));

        instruction.Status.ShouldBe(PaymentStatus.Queued);
        platform.UnitOfWork.Saves.ShouldBe(savesBefore);
    }

    [Fact]
    public async Task The_bank_confirms_a_sent_payment_as_paid()
    {
        var platform = new TestPlatform(new DateOnly(2027, 1, 21));
        var instruction = await QueuedPayment(platform);
        await platform.DispatchPayment().HandleAsync(instruction.PaymentReference);

        await platform.RecordBankOutcome().HandleAsync(new RecordBankOutcomeCommand(instruction.PaymentReference, Paid: true, null));

        instruction.Status.ShouldBe(PaymentStatus.Paid);
    }

    [Fact]
    public async Task A_payment_that_was_never_sent_cannot_be_confirmed_as_paid()
    {
        var platform = new TestPlatform(new DateOnly(2027, 1, 21));
        var instruction = await QueuedPayment(platform);

        var error = await Should.ThrowAsync<BusinessRuleException>(() =>
            platform.RecordBankOutcome().HandleAsync(new RecordBankOutcomeCommand(instruction.PaymentReference, Paid: true, null)));

        error.Code.ShouldBe("INVALID_PAYMENT_STATUS");
    }

    [Fact]
    public async Task An_adviser_cannot_see_another_advisers_payments()
    {
        var platform = new TestPlatform(new DateOnly(2027, 1, 21));
        var planId = await IncomeWithBankAccount(platform, new DateOnly(2027, 1, 1));

        platform.User = new FakeCurrentUser("adviser-2", isAdviser: true);

        (await platform.GetPlanPayments().HandleAsync(planId)).ShouldBeNull();
    }

    private static PolicyIncepted Incepted(DateOnly inceptionDate)
    {
        return new PolicyIncepted(
            Guid.NewGuid(), "PLAN-29", "adviser-1", inceptionDate,
            PurchaseAmount: 5_000_000, CplcMonthlyPremium: 10_000, GrossMonthlyIncome: 30_000,
            YoungestAgeAtInception: 67, AnnuitantDateOfBirth, AnnuitantName: "Jane Doe");
    }

    private static async Task<Guid> IncomeWithBankAccount(TestPlatform platform, DateOnly inceptionDate)
    {
        var message = Incepted(inceptionDate);
        await platform.CreateIncomeSchedule().HandleAsync(Guid.NewGuid(), message);
        await platform.RecordBankAccount().HandleAsync(message.PlanId, Account);
        return message.PlanId;
    }

    private static async Task<PaymentInstruction> QueuedPayment(TestPlatform platform)
    {
        await IncomeWithBankAccount(platform, new DateOnly(2027, 1, 1));
        await platform.StartPaymentRun().HandleAsync(2027, 1);
        return platform.Payments.Instructions.Single();
    }
}
