namespace Annuities.Domain.Quotation;

public enum LivesCovered
{
    Single,
    Joint,
}

// A table of rates by age next birthday (of the younger life, for joint lives) and lives covered.
public sealed class RateTable(string name, Dictionary<(int Age, LivesCovered Lives), decimal> rates)
{
    public decimal GetRate(int age, LivesCovered lives)
    {
        if (!rates.TryGetValue((age, lives), out var rate))
        {
            throw new KeyNotFoundException($"The {name} table has no rate for age {age}, {lives} life.");
        }

        return rate;
    }
}

// The rates in force from EffectiveFrom. A quote is priced on the rates in force on its quote date.
public sealed record RateSet(
    DateOnly EffectiveFrom,
    RateTable CplcPremium,
    RateTable CplaIncome,
    RateTable IncomeAnnuityIncome);
