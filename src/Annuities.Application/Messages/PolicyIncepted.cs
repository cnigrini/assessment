namespace Annuities.Application.Messages;

// Published when a plan is activated. Payments builds the payment schedule from it,
// and Remuneration works out the commission. It carries everything they need.
public sealed record PolicyIncepted(
    Guid PlanId,
    string ProductCode,
    string AdviserId,
    DateOnly InceptionDate,
    decimal PurchaseAmount,
    decimal CplcMonthlyPremium,
    decimal GrossMonthlyIncome,
    int YoungestAgeAtInception,
    DateOnly AnnuitantDateOfBirth,
    string AnnuitantName)
{
    public const string MessageType = "policy.incepted";
}
