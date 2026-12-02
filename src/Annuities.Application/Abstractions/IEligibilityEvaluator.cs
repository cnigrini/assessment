namespace Annuities.Application.Abstractions;

public sealed record RuleOutcome(string RuleName, bool Passed, string Message);

// Runs a product's yes/no rules, e.g. quote eligibility or which onboarding requirements apply.
public interface IEligibilityEvaluator
{
    Task<IReadOnlyList<RuleOutcome>> EvaluateAsync(string productCode, string workflow, object facts);
}

public static class Workflows
{
    public const string QuoteEligibility = "quote-eligibility";
    public const string ApplicationValidation = "application-validation";
    public const string OnboardingRequirements = "onboarding-requirements";
}
