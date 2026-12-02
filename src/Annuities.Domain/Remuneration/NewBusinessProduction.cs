using Annuities.Domain.Common;

namespace Annuities.Domain.Remuneration;

// DIF and Score for new business (appendix A6). They are recorded for reporting; nothing is paid on them.
public sealed record NewBusinessProduction(decimal Dif, decimal Score)
{
    private const decimal DifRate = 0.012m;
    private const decimal ScoreRate = 0.011m;

    public static NewBusinessProduction Calculate(decimal purchaseAmount)
    {
        return new NewBusinessProduction(
            Money.Round(purchaseAmount * DifRate),
            Money.Round(purchaseAmount * ScoreRate));
    }
}
