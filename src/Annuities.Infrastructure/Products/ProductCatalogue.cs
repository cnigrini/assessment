using System.Text.Json;
using Annuities.Application.Abstractions;
using Annuities.Domain.Products;
using Annuities.Domain.Quotation;
using Annuities.Domain.Remuneration;

namespace Annuities.Infrastructure.Products;

// Loads every product in the products folder: products/{code}/product.json and products/{code}/rates/*.json.
public sealed class ProductCatalogue : IProductCatalogue
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly Dictionary<string, Product> _products = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<RateSet>> _rates = new(StringComparer.OrdinalIgnoreCase);

    public ProductCatalogue(string productsFolder)
    {
        foreach (var productFolder in Directory.GetDirectories(productsFolder))
        {
            var product = LoadProduct(Path.Combine(productFolder, "product.json"));
            _products[product.Code] = product;

            _rates[product.Code] = Directory.GetFiles(Path.Combine(productFolder, "rates"), "*.json")
                .Select(LoadRates)
                .OrderBy(rateSet => rateSet.EffectiveFrom)
                .ToList();
        }
    }

    public Product GetProduct(string productCode)
    {
        if (!_products.TryGetValue(productCode, out var product))
        {
            throw new KeyNotFoundException($"Unknown product '{productCode}'.");
        }

        return product;
    }

    public RateSet GetRates(string productCode, DateOnly onDate)
    {
        var product = GetProduct(productCode);

        // The latest rates that were already in force on the date.
        var rates = _rates[product.Code].LastOrDefault(rateSet => rateSet.EffectiveFrom <= onDate);
        if (rates is null)
        {
            throw new InvalidOperationException($"{product.Code} has no rates in force on {onDate}.");
        }

        return rates;
    }

    private static Product LoadProduct(string path)
    {
        var file = Read<ProductFile>(path);

        return new Product(
            file.Code,
            file.Name,
            file.Version,
            file.EffectiveFrom,
            CreatePricingModel(file.Pricing),
            CreateCommissionCalculator(file.Commission));
    }

    // The product file names the classes the product uses. A new product with new behaviour adds a line here.
    private static IPricingModel CreatePricingModel(string name)
    {
        return name switch
        {
            nameof(CapitalPreservationPricing) => new CapitalPreservationPricing(),
            _ => throw new InvalidOperationException($"Unknown pricing model '{name}'."),
        };
    }

    private static ICommissionCalculator CreateCommissionCalculator(string name)
    {
        return name switch
        {
            nameof(CapitalPreservationCommission) => new CapitalPreservationCommission(),
            _ => throw new InvalidOperationException($"Unknown commission calculator '{name}'."),
        };
    }

    private static RateSet LoadRates(string path)
    {
        var file = Read<RatesFile>(path);

        return new RateSet(
            file.EffectiveFrom,
            ToRateTable("CPLC premium", file.CplcPremiumPer1000),
            ToRateTable("CPLA income", file.CplaIncomePer1000),
            ToRateTable("Income Annuity income", file.IncomeAnnuityIncomePer1000));
    }

    // The file holds rates as { "single": { "55": 1.00, ... }, "joint": { ... } }.
    private static RateTable ToRateTable(string name, Dictionary<string, Dictionary<string, decimal>> ratesByLives)
    {
        var rates = new Dictionary<(int Age, LivesCovered Lives), decimal>();

        foreach (var (lives, ratesByAge) in ratesByLives)
        {
            foreach (var (age, rate) in ratesByAge)
            {
                rates[(int.Parse(age), Enum.Parse<LivesCovered>(lives, ignoreCase: true))] = rate;
            }
        }

        return new RateTable(name, rates);
    }

    private static T Read<T>(string path)
    {
        return JsonSerializer.Deserialize<T>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidOperationException($"{path} is empty.");
    }

    private sealed record ProductFile(string Code, string Name, int Version, DateOnly EffectiveFrom, string Pricing, string Commission);

    private sealed record RatesFile(
        DateOnly EffectiveFrom,
        Dictionary<string, Dictionary<string, decimal>> CplcPremiumPer1000,
        Dictionary<string, Dictionary<string, decimal>> CplaIncomePer1000,
        Dictionary<string, Dictionary<string, decimal>> IncomeAnnuityIncomePer1000);
}
