using Annuities.Application.Abstractions;
using Annuities.Application.Applications;
using Annuities.Application.Quotation;
using Annuities.Infrastructure.Rules;

namespace Annuities.Infrastructure.Tests;

// Runs Plan 29's real rules file (products/plan-29/eligibility.rules.json) through RulesEngine.
public class EligibilityRulesTests
{
    private static readonly string ProductsFolder = Path.Combine(AppContext.BaseDirectory, "products");

    private readonly RulesEngineEligibilityEvaluator _evaluator = new(ProductsFolder);

    [Theory]
    [InlineData(55, 55, true)]
    [InlineData(55, 85, true)]
    [InlineData(54, 60, false)]
    [InlineData(60, 86, false)]
    public async Task Each_life_must_be_between_55_and_85(int youngestAge, int oldestAge, bool expected)
    {
        var passed = await RulePassed(Workflows.QuoteEligibility, new QuoteFacts(youngestAge, oldestAge, 1_000_000), "AGE_OUT_OF_RANGE");

        passed.ShouldBe(expected);
    }

    [Theory]
    [InlineData(250_000, true)]
    [InlineData(249_999.99, false)]
    public async Task The_minimum_purchase_amount_is_R250000(decimal purchaseAmount, bool expected)
    {
        var passed = await RulePassed(Workflows.QuoteEligibility, new QuoteFacts(65, 65, purchaseAmount), "BELOW_MINIMUM_PURCHASE");

        passed.ShouldBe(expected);
    }

    [Theory]
    [InlineData(20_000_000, true)]
    [InlineData(20_000_000.01, false)]
    public async Task Amounts_above_R20m_need_a_special_quote(decimal purchaseAmount, bool expected)
    {
        var passed = await RulePassed(Workflows.QuoteEligibility, new QuoteFacts(65, 65, purchaseAmount), "SPECIAL_QUOTE_REQUIRED");

        passed.ShouldBe(expected);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task For_compulsory_money_the_owner_must_be_the_first_life(bool ownerIsFirstLife, bool expected)
    {
        var passed = await RulePassed(Workflows.ApplicationValidation, new ApplicationFacts(ownerIsFirstLife), "OWNER_MUST_BE_FIRST_LIFE");

        passed.ShouldBe(expected);
    }

    [Theory]
    [InlineData(5_000_000, false)]
    [InlineData(5_000_000.01, true)]
    public async Task Medical_evidence_and_an_underwriting_decision_are_required_above_R5m_sum_assured(decimal sumAssured, bool required)
    {
        var medicalEvidence = await RulePassed(Workflows.OnboardingRequirements, new RequirementFacts(sumAssured), "MEDICAL_EVIDENCE");
        var underwriting = await RulePassed(Workflows.OnboardingRequirements, new RequirementFacts(sumAssured), "UNDERWRITING_DECISION");

        medicalEvidence.ShouldBe(required);
        underwriting.ShouldBe(required);
    }

    [Fact]
    public async Task Identity_address_source_of_funds_and_tax_number_are_always_required()
    {
        var outcomes = await _evaluator.EvaluateAsync("PLAN-29", Workflows.OnboardingRequirements, new RequirementFacts(1_000_000));

        var required = outcomes.Where(outcome => outcome.Passed).Select(outcome => outcome.RuleName);
        required.ShouldBe(["IDENTITY_VERIFICATION", "ADDRESS_VERIFICATION", "SOURCE_OF_FUNDS_VERIFICATION", "TAX_NUMBER"]);
    }

    [Fact]
    public async Task A_rule_that_cannot_run_fails_loudly()
    {
        // The quote rules expect QuoteFacts. Given other facts, the expressions cannot run.
        await Should.ThrowAsync<Exception>(() =>
            _evaluator.EvaluateAsync("PLAN-29", Workflows.QuoteEligibility, new RequirementFacts(1_000_000)));
    }

    private async Task<bool> RulePassed(string workflow, object facts, string ruleName)
    {
        var outcomes = await _evaluator.EvaluateAsync("PLAN-29", workflow, facts);
        return outcomes.Single(outcome => outcome.RuleName == ruleName).Passed;
    }
}
