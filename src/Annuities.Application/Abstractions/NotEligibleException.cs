namespace Annuities.Application.Abstractions;

// Thrown when one or more of a product's eligibility rules fail. Carries every failed rule, not just the first.
public sealed class NotEligibleException(IReadOnlyList<RuleOutcome> failedRules)
    : Exception("The request does not meet the product's eligibility rules.")
{
    public IReadOnlyList<RuleOutcome> FailedRules { get; } = failedRules;
}
