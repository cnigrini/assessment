namespace Annuities.Application.Applications;

// The facts the application-validation rules are evaluated against.
public sealed record ApplicationFacts(bool OwnerIsFirstLife);

// The facts the onboarding-requirements rules are evaluated against.
public sealed record RequirementFacts(decimal SumAssured);
