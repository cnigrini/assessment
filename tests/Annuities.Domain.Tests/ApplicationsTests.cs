using Annuities.Domain.Applications;
using Annuities.Domain.Common;
using Annuities.Domain.Quotation;

namespace Annuities.Domain.Tests;

public class InceptionDateRuleTests
{
    private readonly InceptionDateRule _rule = new(TestCalendar.Instance);

    [Theory]
    [InlineData("2026-11-25", "2026-12-01")] // before the last three business days (26, 27, 30 Nov)
    [InlineData("2026-11-26", "2027-01-01")] // third-last business day
    [InlineData("2026-12-26", "2027-01-01")] // Saturday before the last three business days (29, 30, 31 Dec)
    [InlineData("2026-12-28", "2027-01-01")]
    [InlineData("2026-12-29", "2027-02-01")]
    [InlineData("2026-12-31", "2027-02-01")]
    [InlineData("2027-01-31", "2027-03-01")] // Sunday after the last business day
    public void Starts_on_the_first_of_next_month_unless_in_the_last_three_business_days(string requirementsMetOn, string expected)
    {
        _rule.InceptionDate(DateOnly.Parse(requirementsMetOn)).ShouldBe(DateOnly.Parse(expected));
    }
}

public class AnnuityApplicationTests
{
    // Appendix A2: every annuitant must have a tax number, so completing that requirement records it.
    [Fact]
    public void Recording_the_tax_number_completes_the_tax_number_requirement()
    {
        var application = Capture([Jane], ["TAX_NUMBER"]);

        application.RecordTaxNumber("0123456789", new DateOnly(2026, 12, 3));

        application.TaxNumber.ShouldBe("0123456789");
        application.Requirements.Single().CompletedOn.ShouldBe(new DateOnly(2026, 12, 3));
    }

    [Fact]
    public void The_tax_number_requirement_cannot_be_ticked_off_without_the_number()
    {
        var application = Capture([Jane], ["TAX_NUMBER"]);

        Should.Throw<BusinessRuleException>(() => application.CompleteRequirement(application.Requirements[0].Id, new DateOnly(2026, 12, 3)))
            .Code.ShouldBe("RECORD_TAX_NUMBER_INSTEAD");
    }

    // Assumption Q11: a tax number has 10 digits.
    [Theory]
    [InlineData("012345678")]
    [InlineData("01234567890")]
    [InlineData("01234S6789")]
    public void A_tax_number_must_have_ten_digits(string taxNumber)
    {
        var application = Capture([Jane], ["TAX_NUMBER"]);

        Should.Throw<BusinessRuleException>(() => application.RecordTaxNumber(taxNumber, new DateOnly(2026, 12, 3)))
            .Code.ShouldBe("INVALID_TAX_NUMBER");
    }

    private static readonly Person Jane = new("Jane Doe", "6106155000080", new DateOnly(1961, 6, 15));
    private static readonly Person John = new("John Doe", "6303105000081", new DateOnly(1963, 3, 10));

    [Fact]
    public void Identity_address_and_source_of_funds_are_required_for_every_life()
    {
        var application = Capture([Jane, John], ["IDENTITY_VERIFICATION", "ADDRESS_VERIFICATION", "SOURCE_OF_FUNDS_VERIFICATION", "TAX_NUMBER"]);

        application.Status.ShouldBe(ApplicationStatus.AwaitingRequirements);
        application.Requirements.Count(r => r.Type == "IDENTITY_VERIFICATION").ShouldBe(2);
        application.Requirements.Count(r => r.Type == "TAX_NUMBER").ShouldBe(1);
        application.Requirements.Count.ShouldBe(7);
    }

    [Fact]
    public void The_lives_must_be_the_ones_that_were_quoted()
    {
        var quote = TestQuotes.Priced([Jane.DateOfBirth]);

        Should.Throw<BusinessRuleException>(() => AnnuityApplication.Capture(quote, [John], ["TAX_NUMBER"]))
            .Code.ShouldBe("LIVES_DO_NOT_MATCH_QUOTE");
    }

    [Fact]
    public void Is_ready_once_funds_have_cleared_and_every_requirement_is_complete()
    {
        var application = Capture([Jane], ["IDENTITY_VERIFICATION", "TAX_NUMBER"]);

        application.CompleteRequirement(application.Requirements[0].Id, new DateOnly(2026, 12, 2));
        application.RecordFundsCleared(new DateOnly(2026, 12, 4));
        application.IsReadyForActivation.ShouldBeFalse();

        application.RecordTaxNumber("0123456789", new DateOnly(2026, 12, 3));
        application.IsReadyForActivation.ShouldBeTrue();
    }

    [Fact]
    public void Requirements_are_met_on_the_later_of_funds_cleared_and_the_last_requirement()
    {
        var application = Capture([Jane], ["IDENTITY_VERIFICATION"]);

        application.RecordFundsCleared(new DateOnly(2026, 12, 4));
        application.CompleteRequirement(application.Requirements[0].Id, new DateOnly(2026, 12, 7));

        application.RequirementsMetOn.ShouldBe(new DateOnly(2026, 12, 7));
    }

    [Fact]
    public void A_new_quote_must_be_accepted_before_the_application_can_complete()
    {
        var application = Capture([Jane], ["IDENTITY_VERIFICATION"]);
        application.CompleteRequirement(application.Requirements[0].Id, new DateOnly(2026, 12, 2));
        application.RecordFundsCleared(new DateOnly(2026, 12, 10));

        var newQuoteId = Guid.NewGuid();
        application.RequireNewQuote(newQuoteId);
        application.Status.ShouldBe(ApplicationStatus.RequoteRequired);
        application.IsReadyForActivation.ShouldBeFalse();

        application.AcceptNewQuote(new DateOnly(2026, 12, 11));
        application.QuoteId.ShouldBe(newQuoteId);
        application.IsReadyForActivation.ShouldBeTrue();
        application.RequirementsMetOn.ShouldBe(new DateOnly(2026, 12, 11));
    }

    [Fact]
    public void Cleared_funds_can_only_be_recorded_once()
    {
        var application = Capture([Jane], ["IDENTITY_VERIFICATION"]);
        application.RecordFundsCleared(new DateOnly(2026, 12, 4));

        Should.Throw<BusinessRuleException>(() => application.RecordFundsCleared(new DateOnly(2026, 12, 5)))
            .Code.ShouldBe("FUNDS_ALREADY_CLEARED");
    }

    private static AnnuityApplication Capture(List<Person> lives, string[] requirementTypes)
    {
        var quote = TestQuotes.Priced(lives.Select(life => life.DateOfBirth).ToList());
        return AnnuityApplication.Capture(quote, lives, requirementTypes);
    }
}

public class QuoteAcceptanceTests
{
    [Fact]
    public void A_valid_quote_can_be_accepted_up_to_its_expiry_date()
    {
        var quote = TestQuotes.Priced([new DateOnly(1961, 6, 15)]);

        quote.Accept(quote.ExpiryDate);

        quote.Status.ShouldBe(QuoteStatus.Accepted);
    }

    [Fact]
    public void An_expired_quote_cannot_be_accepted()
    {
        var quote = TestQuotes.Priced([new DateOnly(1961, 6, 15)]);

        Should.Throw<BusinessRuleException>(() => quote.Accept(quote.ExpiryDate.AddDays(1))).Code.ShouldBe("QUOTE_EXPIRED");
    }

    [Fact]
    public void A_quote_can_only_be_accepted_once()
    {
        var quote = TestQuotes.Priced([new DateOnly(1961, 6, 15)]);
        quote.Accept(quote.QuoteDate);

        Should.Throw<BusinessRuleException>(() => quote.Accept(quote.QuoteDate)).Code.ShouldBe("QUOTE_NOT_ACCEPTABLE");
    }
}
