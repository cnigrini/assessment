using Annuities.Domain.Products;
using Annuities.Domain.Quotation;

namespace Annuities.Application.Abstractions;

public interface IProductCatalogue
{
    Product GetProduct(string productCode);

    // The rates in force on the given date (appendix A2: a new quote uses the rates on the date funds cleared).
    RateSet GetRates(string productCode, DateOnly onDate);
}
