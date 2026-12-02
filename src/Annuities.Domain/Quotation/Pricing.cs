namespace Annuities.Domain.Quotation;

public sealed record PricingInput(decimal PurchaseAmount, decimal AdviserFeeRate, int Age, LivesCovered Lives);

public sealed record PricingResult(
    decimal AdviserFee,
    decimal NetInvestment,
    decimal SumAssured,
    decimal CplcMonthlyPremium,
    decimal CplaPurchasePrice,
    decimal IncomeAnnuityPurchasePrice,
    decimal GrossMonthlyIncome);

// Products are priced differently, so each product has its own pricing model.
public interface IPricingModel
{
    PricingResult Price(PricingInput input, RateSet rates);
}
