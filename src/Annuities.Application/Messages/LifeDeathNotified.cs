namespace Annuities.Application.Messages;

// Published when a death is notified on a plan. Payments stops what is due after the date of death.
// Claims and Remuneration would also react to it (design only).
public sealed record LifeDeathNotified(Guid PlanId, string PersonIdNumber, DateOnly DateOfDeath, DateOnly NotifiedOn)
{
    public const string MessageType = "life.death-notified";
}
