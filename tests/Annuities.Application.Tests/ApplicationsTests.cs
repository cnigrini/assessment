using Annuities.Application.Abstractions;
using Annuities.Application.Applications;
using Annuities.Application.Messages;
using Annuities.Application.Quotation;
using Annuities.Domain.AnnuityAdministration;
using Annuities.Domain.Applications;
using Annuities.Domain.Common;
using Annuities.Domain.Quotation;

namespace Annuities.Application.Tests;

public class ApplicationFlowTests
{
    private static readonly Person Jane = new("Jane Doe", "6106155000080", new DateOnly(1961, 6, 15));
    private static readonly Person Peter = new("Peter van Wyk", "5802105123081", new DateOnly(1958, 2, 10));
    private static readonly Person Anna = new("Anna van Wyk", "6209010456082", new DateOnly(1962, 9, 1));

    // Appendix A2 and assumption AG2: ages are checked again at the actual inception date. Here the requirements are
    // met in the last three business days of December, so inception moves to 1 February 2027, and by then the life
    // (born 15 January 1942) is 86 next birthday.
    [Fact]
    public async Task The_plan_does_not_start_if_a_life_is_too_old_at_the_actual_inception_date()
    {
        var platform = new TestPlatform(new DateOnly(2026, 12, 24));
        var older = new Person("Old Timer", "4201155000089", new DateOnly(1942, 1, 15));
        var quote = await platform.CreateQuote().HandleAsync(new CreateQuoteCommand("PLAN-29", 1_000_000, 0.02m, [older.DateOfBirth]));
        var application = (await platform.CaptureApplication().HandleAsync(new CaptureApplicationCommand(quote.Id, older.IdNumber, [older])))!;
        await CompleteAllRequirements(platform, application);
        platform.Eligibility.FailingRules.Add("AGE_OUT_OF_RANGE");
        var savesBefore = platform.UnitOfWork.Saves;

        var error = await Should.ThrowAsync<NotEligibleException>(() =>
            platform.RecordFundsCleared().HandleAsync(application.Id, new DateOnly(2026, 12, 29)));

        error.FailedRules.ShouldHaveSingleItem().RuleName.ShouldBe("AGE_OUT_OF_RANGE");
        platform.Eligibility.LastFacts.ShouldBe(new QuoteFacts(86, 86, 1_000_000));
        platform.Plans.Plans.ShouldBeEmpty();
        platform.UnitOfWork.Saves.ShouldBe(savesBefore);
    }

    // Assumption PY1: the annuitant is the first life. The lives are reversed here, as the database may return them.
    [Fact]
    public async Task The_annuitant_is_the_first_life_even_if_the_lives_come_back_in_another_order()
    {
        var platform = new TestPlatform(new DateOnly(2026, 12, 1));
        var quote = await platform.CreateQuote().HandleAsync(new CreateQuoteCommand("PLAN-29", 1_000_000, 0.02m, [Peter.DateOfBirth, Anna.DateOfBirth]));
        var application = (await platform.CaptureApplication().HandleAsync(new CaptureApplicationCommand(quote.Id, Peter.IdNumber, [Peter, Anna])))!;
        application.Lives.Reverse();

        await CompleteAllRequirements(platform, application);
        await platform.RecordFundsCleared().HandleAsync(application.Id, new DateOnly(2026, 12, 3));

        var (_, message) = platform.Outbox.Events.ShouldHaveSingleItem();
        var incepted = message.ShouldBeOfType<PolicyIncepted>();
        incepted.AnnuitantDateOfBirth.ShouldBe(Peter.DateOfBirth);

        // Commission uses the younger life (assumption AG3): Anna, born 1 September 1962, is 65 next birthday on 1 January 2027.
        incepted.YoungestAgeAtInception.ShouldBe(65);
    }

    [Fact]
    public async Task Capturing_an_application_accepts_the_quote_and_builds_the_checklist()
    {
        var platform = new TestPlatform(new DateOnly(2026, 12, 1));
        var quote = await CreateQuote(platform);

        var application = await platform.CaptureApplication().HandleAsync(new CaptureApplicationCommand(quote.Id, Jane.IdNumber, [Jane]));

        quote.Status.ShouldBe(QuoteStatus.Accepted);
        application!.Status.ShouldBe(ApplicationStatus.AwaitingRequirements);
        application.Requirements.Select(requirement => requirement.Type).ShouldBe(["IDENTITY_VERIFICATION", "TAX_NUMBER"]);
    }

    [Fact]
    public async Task For_compulsory_money_the_owner_must_be_the_first_life()
    {
        var platform = new TestPlatform(new DateOnly(2026, 12, 1));
        var quote = await CreateQuote(platform);
        platform.Eligibility.FailingRules.Add("OWNER_MUST_BE_FIRST_LIFE");

        await Should.ThrowAsync<NotEligibleException>(() =>
            platform.CaptureApplication().HandleAsync(new CaptureApplicationCommand(quote.Id, "someone-else", [Jane])));
    }

    [Fact]
    public async Task An_adviser_cannot_apply_on_another_advisers_quote()
    {
        var platform = new TestPlatform(new DateOnly(2026, 12, 1));
        var quote = await CreateQuote(platform);
        platform.User = new FakeCurrentUser("adviser-2", isAdviser: true);

        var application = await platform.CaptureApplication().HandleAsync(new CaptureApplicationCommand(quote.Id, Jane.IdNumber, [Jane]));

        application.ShouldBeNull();
    }

    [Fact]
    public async Task The_plan_is_activated_when_the_last_requirement_is_met()
    {
        var platform = new TestPlatform(new DateOnly(2026, 12, 1));
        var application = await Capture(platform);

        await CompleteAllRequirements(platform, application);
        platform.Plans.Plans.ShouldBeEmpty();

        await platform.RecordFundsCleared().HandleAsync(application.Id, new DateOnly(2026, 12, 3));

        var plan = platform.Plans.Plans.ShouldHaveSingleItem();
        plan.ScheduleIssuedOn.ShouldBe(new DateOnly(2026, 12, 3));
        plan.InceptionDate.ShouldBe(new DateOnly(2027, 1, 1));
        application.Status.ShouldBe(ApplicationStatus.Completed);
        application.PlanId.ShouldBe(plan.Id);
        platform.AuditLog.Actions.ShouldContain("PlanActivated");
    }

    [Fact]
    public async Task Activating_the_plan_publishes_policy_incepted_through_the_outbox()
    {
        var platform = new TestPlatform(new DateOnly(2026, 12, 1));
        var application = await Capture(platform);
        await CompleteAllRequirements(platform, application);

        await platform.RecordFundsCleared().HandleAsync(application.Id, new DateOnly(2026, 12, 3));

        var plan = platform.Plans.Plans.Single();
        var (type, message) = platform.Outbox.Events.ShouldHaveSingleItem();
        type.ShouldBe("policy.incepted");
        var incepted = message.ShouldBeOfType<PolicyIncepted>();
        incepted.PlanId.ShouldBe(plan.Id);
        incepted.InceptionDate.ShouldBe(new DateOnly(2027, 1, 1));
        incepted.PurchaseAmount.ShouldBe(1_000_000);
        incepted.CplcMonthlyPremium.ShouldBe(plan.Covers.Single(cover => cover.Type == CoverType.CapitalPreservationLifeCover).MonthlyAmount);
        incepted.YoungestAgeAtInception.ShouldBe(AgeCalculator.AgeNextBirthday(Jane.DateOfBirth, new DateOnly(2027, 1, 1)));
        incepted.AnnuitantDateOfBirth.ShouldBe(Jane.DateOfBirth);
    }

    [Fact]
    public async Task Requirements_met_in_the_last_three_business_days_start_the_plan_a_month_later()
    {
        // Quoted on 24 December 2026; funds clear on 29 December, the third-last business day.
        var platform = new TestPlatform(new DateOnly(2026, 12, 24));
        var application = await Capture(platform);
        await CompleteAllRequirements(platform, application);

        await platform.RecordFundsCleared().HandleAsync(application.Id, new DateOnly(2026, 12, 29));

        platform.Plans.Plans.ShouldHaveSingleItem().InceptionDate.ShouldBe(new DateOnly(2027, 2, 1));
    }

    [Fact]
    public async Task Funds_that_clear_after_the_quote_expires_need_a_new_quote_at_that_dates_rates()
    {
        var platform = new TestPlatform(new DateOnly(2026, 12, 1));
        var application = await Capture(platform);
        await CompleteAllRequirements(platform, application);

        // The quote expired on 8 December.
        await platform.RecordFundsCleared().HandleAsync(application.Id, new DateOnly(2026, 12, 10));

        application.Status.ShouldBe(ApplicationStatus.RequoteRequired);
        application.NewQuoteId.ShouldNotBeNull();
        platform.Catalogue.LastRatesDate.ShouldBe(new DateOnly(2026, 12, 10));
        platform.Plans.Plans.ShouldBeEmpty();

        await platform.AcceptNewQuote().HandleAsync(application.Id);

        application.Status.ShouldBe(ApplicationStatus.Completed);
        platform.Plans.Plans.ShouldHaveSingleItem().QuoteId.ShouldBe(application.QuoteId);
    }

    private static Task<Quote> CreateQuote(TestPlatform platform)
    {
        return platform.CreateQuote().HandleAsync(new CreateQuoteCommand("PLAN-29", 1_000_000, 0.02m, [Jane.DateOfBirth]));
    }

    private static async Task<AnnuityApplication> Capture(TestPlatform platform)
    {
        var quote = await CreateQuote(platform);
        return (await platform.CaptureApplication().HandleAsync(new CaptureApplicationCommand(quote.Id, Jane.IdNumber, [Jane])))!;
    }

    private static Task CompleteAllRequirements(TestPlatform platform, AnnuityApplication application)
    {
        return platform.CompleteEveryRequirement(application);
    }
}
