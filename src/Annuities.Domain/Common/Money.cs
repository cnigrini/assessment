namespace Annuities.Domain.Common;

public static class Money
{
    // All amounts are rounded to the nearest cent at each calculation step.
    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
