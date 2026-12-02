using Annuities.Domain.Common;
using Annuities.Domain.Payments;

namespace Annuities.Domain.Tests;

public class PaymentDateRuleTests
{
    private readonly PaymentDateRule _rule = new(TestCalendar.Instance);

    [Theory]
    [InlineData(2027, 1, "2027-01-25", "2027-01-21")]  // the 25th is a Monday
    [InlineData(2026, 12, "2026-12-24", "2026-12-22")] // the 25th is Christmas Day
    [InlineData(2027, 4, "2027-04-23", "2027-04-21")]  // the 25th is a Sunday
    [InlineData(2027, 9, "2027-09-23", "2027-09-21")]  // the 25th is a Saturday and the 24th is Heritage Day
    public void Pays_on_the_25th_or_the_business_day_before_and_instructs_two_business_days_earlier(
        int year, int month, string expectedPayment, string expectedInstruction)
    {
        var dates = _rule.For(year, month);

        dates.PaymentDate.ShouldBe(DateOnly.Parse(expectedPayment));
        dates.InstructionDate.ShouldBe(DateOnly.Parse(expectedInstruction));
    }
}

public class IncomeTaxCalculatorTests
{
    // The annual tax table and rebates exactly as given in appendix A5 of the brief.
    internal static readonly TaxTables Tables = new(
        Bands:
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

    [Fact]
    public void Brief_example_compulsory_R30000_a_month_at_age_66()
    {
        var result = IncomeTaxCalculator.MonthlyTax(30_000, 66, Tables);

        result.AnnualIncome.ShouldBe(360_000);
        result.AnnualTax.ShouldBe(73_600);
        result.Rebates.ShouldBe(26_500);
        result.MonthlyTax.ShouldBe(3_925);
        result.NetMonthlyIncome.ShouldBe(26_075);
    }

    // Each step is rounded to the cent: R75,576.20 x 26% = R19,649.812, which rounds to R19,649.81.
    [Fact]
    public void Each_step_of_the_tax_is_rounded_to_the_cent()
    {
        var result = IncomeTaxCalculator.MonthlyTax(27_131.35m, 66, Tables);

        result.AnnualIncome.ShouldBe(325_576.20m);
        result.AnnualTax.ShouldBe(64_649.81m);
        result.MonthlyTax.ShouldBe(3_179.15m);   // (64,649.81 - 26,500) / 12 = 3,179.1508
        result.NetMonthlyIncome.ShouldBe(23_952.20m);
    }

    [Fact]
    public void From_age_75_all_three_rebates_apply()
    {
        var result = IncomeTaxCalculator.MonthlyTax(30_000, 75, Tables);

        result.Rebates.ShouldBe(29_700);
        result.MonthlyTax.ShouldBe(3_658.33m);   // (73,600 - 29,700) / 12 = 3,658.333
    }

    [Theory]
    [InlineData(64, 17_000)]
    [InlineData(65, 26_500)]
    [InlineData(74, 26_500)]
    [InlineData(75, 29_700)]
    public void Rebates_increase_from_ages_65_and_75(int age, decimal expected)
    {
        Tables.RebatesFor(age).ShouldBe(expected);
    }

    [Fact]
    public void Tax_is_never_below_nil()
    {
        IncomeTaxCalculator.MonthlyTax(1_000, 70, Tables).MonthlyTax.ShouldBe(0);
    }

    // At each threshold the tax equals the next band's base tax, so the bands join up with no gap.
    [Theory]
    [InlineData(250_000, 45_000)]
    [InlineData(250_001, 45_000.26)]
    [InlineData(400_000, 84_000)]
    [InlineData(550_000, 130_500)]
    [InlineData(750_000, 202_500)]
    [InlineData(800_000, 222_500)]
    public void Annual_tax_at_band_edges(decimal annualIncome, decimal expected)
    {
        Tables.AnnualTaxOn(annualIncome).ShouldBe(expected);
    }
}

public class PaymentRunTests
{
    [Fact]
    public void The_run_totals_add_up_every_payment()
    {
        var dates = new PaymentDates(new DateOnly(2027, 1, 25), new DateOnly(2027, 1, 21));
        var first = PaymentInstruction.Create(Schedule(30_000), new DateOnly(2027, 1, 1), dates, IncomeTaxCalculatorTests.Tables);
        var second = PaymentInstruction.Create(Schedule(27_131.35m), new DateOnly(2027, 1, 1), dates, IncomeTaxCalculatorTests.Tables);

        var run = PaymentRun.Record(new DateOnly(2027, 1, 1), dates, [first, second], plansWithoutBankAccount: 1, DateTimeOffset.UnixEpoch);

        run.InstructionCount.ShouldBe(2);
        run.TotalGross.ShouldBe(57_131.35m);
        run.TotalTax.ShouldBe(3_925 + 3_179.15m);
        run.TotalNet.ShouldBe(26_075 + 23_952.20m);
        run.PlansWithoutBankAccount.ShouldBe(1);
    }

    // Born on 15 June 1960, so aged 66 on 25 January 2027, as in the brief's tax example.
    private static IncomeSchedule Schedule(decimal grossMonthlyIncome)
    {
        var schedule = IncomeSchedule.Create(Guid.NewGuid(), "adviser-1", new DateOnly(2027, 1, 1), grossMonthlyIncome, "Jane Doe", new DateOnly(1960, 6, 15));
        schedule.RecordBankAccount(new BankAccount("Jane Doe", "1234567890", "250655"));
        return schedule;
    }
}

public class PaymentInstructionTests
{
    private static readonly PaymentDates January2027 = new(new DateOnly(2027, 1, 25), new DateOnly(2027, 1, 21));

    // Assumption T1: the rebates follow the age last birthday on the payment date, 25 January 2027.
    [Theory]
    [InlineData("1962-01-24", 65, 3_925.00)]  // turned 65 the day before: primary and secondary rebates
    [InlineData("1962-01-26", 64, 4_716.67)]  // turns 65 the day after: primary rebate only
    public void Tax_uses_the_age_on_the_payment_date(string dateOfBirth, int expectedAge, decimal expectedTax)
    {
        var schedule = Schedule(DateOnly.Parse(dateOfBirth));

        var instruction = PaymentInstruction.Create(schedule, new DateOnly(2027, 1, 1), January2027, IncomeTaxCalculatorTests.Tables);

        instruction.AgeOnPaymentDate.ShouldBe(expectedAge);
        instruction.Tax.MonthlyTax.ShouldBe(expectedTax);
        instruction.Status.ShouldBe(PaymentStatus.Queued);
    }

    [Fact]
    public void Income_cannot_be_paid_without_a_bank_account()
    {
        var schedule = IncomeSchedule.Create(Guid.NewGuid(), "adviser-1", new DateOnly(2027, 1, 1), 30_000, "Jane Doe", new DateOnly(1960, 6, 15));

        Should.Throw<BusinessRuleException>(() =>
            PaymentInstruction.Create(schedule, new DateOnly(2027, 1, 1), January2027, IncomeTaxCalculatorTests.Tables))
            .Code.ShouldBe("NO_BANK_ACCOUNT");
    }

    [Fact]
    public void A_payment_with_an_unknown_outcome_is_never_marked_as_sent()
    {
        var instruction = PaymentInstruction.Create(Schedule(new DateOnly(1960, 6, 15)), new DateOnly(2027, 1, 1), January2027, IncomeTaxCalculatorTests.Tables);
        instruction.MarkOutcomeUnknown();

        Should.Throw<BusinessRuleException>(instruction.MarkSent).Code.ShouldBe("INVALID_PAYMENT_STATUS");
    }

    [Fact]
    public void A_queued_payment_can_be_stopped_but_a_sent_one_cannot()
    {
        var queued = PaymentInstruction.Create(Schedule(new DateOnly(1960, 6, 15)), new DateOnly(2027, 1, 1), January2027, IncomeTaxCalculatorTests.Tables);
        var sent = PaymentInstruction.Create(Schedule(new DateOnly(1960, 6, 15)), new DateOnly(2027, 1, 1), January2027, IncomeTaxCalculatorTests.Tables);
        sent.MarkSent();

        queued.Stop();

        queued.Status.ShouldBe(PaymentStatus.Stopped);
        Should.Throw<BusinessRuleException>(sent.Stop).Code.ShouldBe("INVALID_PAYMENT_STATUS");
    }

    [Fact]
    public void A_sent_payment_can_be_paid_or_returned()
    {
        var paid = PaymentInstruction.Create(Schedule(new DateOnly(1960, 6, 15)), new DateOnly(2027, 1, 1), January2027, IncomeTaxCalculatorTests.Tables);
        var returned = PaymentInstruction.Create(Schedule(new DateOnly(1960, 6, 15)), new DateOnly(2027, 1, 1), January2027, IncomeTaxCalculatorTests.Tables);
        paid.MarkSent();
        returned.MarkSent();

        paid.MarkPaid();
        returned.MarkReturned("Account closed");

        paid.Status.ShouldBe(PaymentStatus.Paid);
        returned.Status.ShouldBe(PaymentStatus.Failed);
        returned.FailureReason.ShouldBe("Account closed");
    }

    private static IncomeSchedule Schedule(DateOnly annuitantDateOfBirth)
    {
        var schedule = IncomeSchedule.Create(Guid.NewGuid(), "adviser-1", new DateOnly(2027, 1, 1), 30_000, "Jane Doe", annuitantDateOfBirth);
        schedule.RecordBankAccount(new BankAccount("Jane Doe", "1234567890", "250655"));
        return schedule;
    }
}

public class IncomeScheduleTests
{
    // Appendix A2: the bank account must be in the annuitant's name.
    [Fact]
    public void The_bank_account_must_be_in_the_annuitants_name()
    {
        var schedule = IncomeSchedule.Create(Guid.NewGuid(), "adviser-1", new DateOnly(2027, 1, 1), 30_000, "Jane Doe", new DateOnly(1960, 6, 15));

        Should.Throw<BusinessRuleException>(() => schedule.RecordBankAccount(new BankAccount("John Doe", "1234567890", "250655")))
            .Code.ShouldBe("ACCOUNT_NOT_IN_ANNUITANTS_NAME");
        schedule.BankAccount.ShouldBeNull();
    }

    [Fact]
    public void Capitals_and_extra_spaces_in_the_account_holder_do_not_matter()
    {
        var schedule = IncomeSchedule.Create(Guid.NewGuid(), "adviser-1", new DateOnly(2027, 1, 1), 30_000, "Jane Doe", new DateOnly(1960, 6, 15));

        schedule.RecordBankAccount(new BankAccount("  JANE   doe ", "1234567890", "250655"));

        schedule.BankAccount.ShouldNotBeNull();
    }

    [Fact]
    public void The_first_payment_month_is_the_inception_month()
    {
        var schedule = IncomeSchedule.Create(Guid.NewGuid(), "adviser-1", new DateOnly(2027, 2, 1), 30_000, "Jane Doe", new DateOnly(1960, 6, 15));

        schedule.IsDueFor(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 25)).ShouldBeFalse();
        schedule.IsDueFor(new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 25)).ShouldBeTrue();
        schedule.IsDueFor(new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 25)).ShouldBeTrue();
    }

    // Appendix A4: payments due after the date of death are stopped.
    [Fact]
    public void Nothing_with_a_payment_date_after_the_date_of_death_is_due()
    {
        var schedule = IncomeSchedule.Create(Guid.NewGuid(), "adviser-1", new DateOnly(2027, 1, 1), 30_000, "Jane Doe", new DateOnly(1960, 6, 15));

        schedule.StopPaymentsAfter(new DateOnly(2027, 2, 25));

        schedule.IsDueFor(new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 25)).ShouldBeTrue();
        schedule.IsDueFor(new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 25)).ShouldBeFalse();
    }
}
