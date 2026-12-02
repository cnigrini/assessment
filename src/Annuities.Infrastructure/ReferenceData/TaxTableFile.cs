using System.Text.Json;
using Annuities.Domain.Payments;

namespace Annuities.Infrastructure.ReferenceData;

public static class TaxTableFile
{
    // reference-data/tax-table.json holds the annual tax table and rebates from appendix A5.
    public static TaxTables Load(string path)
    {
        return JsonSerializer.Deserialize<TaxTables>(File.ReadAllText(path), new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException($"{path} is empty.");
    }
}
