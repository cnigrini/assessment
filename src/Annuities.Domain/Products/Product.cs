using Annuities.Domain.Quotation;
using Annuities.Domain.Remuneration;

namespace Annuities.Domain.Products;

// A product the platform sells, e.g. Plan 29. Its definition comes from products/{code}/product.json,
// which names the pricing model and commission calculator the product uses.
public sealed record Product(
    string Code,
    string Name,
    int Version,
    DateOnly EffectiveFrom,
    IPricingModel Pricing,
    ICommissionCalculator Commission);
