using Annuities.Application.Abstractions;
using Annuities.Application.Quotation;
using Annuities.Domain.Quotation;

namespace Annuities.Application.Tests;

public class CreateQuoteTests
{
    // Today is 1 December 2026, so the expected inception date is 1 January 2027.
    private readonly TestPlatform _platform = new(new DateOnly(2026, 12, 1));

    [Fact]
    public async Task Creates_a_priced_quote_that_is_valid_for_seven_days()
    {
        var quote = await _platform.CreateQuote().HandleAsync(Command(1_000_000, new DateOnly(1961, 6, 15)));

        quote.Status.ShouldBe(QuoteStatus.Valid);
        quote.QuoteDate.ShouldBe(new DateOnly(2026, 12, 1));
        quote.ExpiryDate.ShouldBe(new DateOnly(2026, 12, 8));
        quote.AdviserId.ShouldBe("adviser-1");
        quote.Pricing.ShouldNotBeNull();
        _platform.Quotes.Quotes.ShouldHaveSingleItem().ShouldBe(quote);
    }

    [Fact]
    public async Task Saves_the_quote_and_its_audit_entry_together()
    {
        await _platform.CreateQuote().HandleAsync(Command(1_000_000, new DateOnly(1961, 6, 15)));

        _platform.AuditLog.Actions.ShouldBe(["QuoteCreated"]);
        _platform.UnitOfWork.Saves.ShouldBe(1);
    }

    [Fact]
    public async Task Ages_are_checked_at_the_expected_inception_date()
    {
        // Age next birthday is 55 today, but 56 on 1 January 2027 (the birthday is on 20 December).
        await _platform.CreateQuote().HandleAsync(Command(1_000_000, new DateOnly(1971, 12, 20)));

        _platform.Eligibility.LastFacts.ShouldBeOfType<QuoteFacts>().YoungestAge.ShouldBe(56);
    }

    [Fact]
    public async Task Joint_lives_pass_the_youngest_and_oldest_ages_to_the_rules()
    {
        var quote = await _platform.CreateQuote().HandleAsync(Command(1_000_000, new DateOnly(1961, 6, 15), new DateOnly(1963, 3, 10)));

        var facts = _platform.Eligibility.LastFacts.ShouldBeOfType<QuoteFacts>();
        facts.YoungestAge.ShouldBe(64);
        facts.OldestAge.ShouldBe(66);
        quote.Lives.ShouldBe(LivesCovered.Joint);
    }

    [Fact]
    public async Task Rejects_a_quote_with_every_failed_rule_and_saves_nothing()
    {
        _platform.Eligibility.FailingRules.AddRange(["AGE_OUT_OF_RANGE", "BELOW_MINIMUM_PURCHASE"]);

        var exception = await Should.ThrowAsync<NotEligibleException>(() =>
            _platform.CreateQuote().HandleAsync(Command(100_000, new DateOnly(1990, 1, 1))));

        exception.FailedRules.Select(rule => rule.RuleName).ShouldBe(["AGE_OUT_OF_RANGE", "BELOW_MINIMUM_PURCHASE"]);
        _platform.Quotes.Quotes.ShouldBeEmpty();
        _platform.UnitOfWork.Saves.ShouldBe(0);
    }

    [Fact]
    public async Task Refers_amounts_above_R20m_for_a_special_quote()
    {
        _platform.Eligibility.FailingRules.Add("SPECIAL_QUOTE_REQUIRED");

        var quote = await _platform.CreateQuote().HandleAsync(Command(25_000_000, new DateOnly(1961, 6, 15)));

        quote.Status.ShouldBe(QuoteStatus.ReferredForSpecialQuote);
        quote.Pricing.ShouldBeNull();
    }

    [Fact]
    public async Task A_special_quote_amount_is_still_rejected_if_another_rule_fails()
    {
        _platform.Eligibility.FailingRules.AddRange(["SPECIAL_QUOTE_REQUIRED", "AGE_OUT_OF_RANGE"]);

        var exception = await Should.ThrowAsync<NotEligibleException>(() =>
            _platform.CreateQuote().HandleAsync(Command(25_000_000, new DateOnly(1990, 1, 1))));

        exception.FailedRules.ShouldHaveSingleItem().RuleName.ShouldBe("AGE_OUT_OF_RANGE");
    }

    private static CreateQuoteCommand Command(decimal purchaseAmount, params DateOnly[] datesOfBirth)
    {
        return new CreateQuoteCommand("PLAN-29", purchaseAmount, 0.02m, [.. datesOfBirth]);
    }
}

public class GetQuoteTests
{
    private readonly TestPlatform _platform = new(new DateOnly(2026, 12, 1));

    [Theory]
    [InlineData("adviser-1", true, true)]   // the adviser who created it
    [InlineData("adviser-2", true, false)]  // another adviser
    [InlineData("admin-1", false, true)]    // an administrator
    public async Task Advisers_only_see_their_own_quotes(string userId, bool isAdviser, bool canSee)
    {
        var quote = await _platform.CreateQuote().HandleAsync(new CreateQuoteCommand("PLAN-29", 1_000_000, 0, [new DateOnly(1961, 6, 15)]));

        _platform.User = new FakeCurrentUser(userId, isAdviser);
        var found = await _platform.GetQuote().HandleAsync(quote.Id);

        (found is not null).ShouldBe(canSee);
    }
}
