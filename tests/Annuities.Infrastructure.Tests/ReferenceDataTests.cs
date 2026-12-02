using Annuities.Domain.Payments;
using Annuities.Infrastructure.ReferenceData;

namespace Annuities.Infrastructure.Tests;

public class ReferenceDataTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "reference-data");

    [Fact]
    public void The_tax_table_file_gives_the_briefs_tax_example()
    {
        var tables = TaxTableFile.Load(Path.Combine(Folder, "tax-table.json"));

        tables.Bands.Count.ShouldBe(5);
        IncomeTaxCalculator.MonthlyTax(30_000, 66, tables).MonthlyTax.ShouldBe(3_925);
    }
}
