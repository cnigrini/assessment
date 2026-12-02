using System.Text.Json;

namespace Annuities.Infrastructure.ReferenceData;

public static class PublicHolidays
{
    // reference-data/public-holidays.json is a list of dates, e.g. ["2026-12-25", "2026-12-26"].
    public static List<DateOnly> Load(string path)
    {
        return JsonSerializer.Deserialize<List<DateOnly>>(File.ReadAllText(path))
            ?? throw new InvalidOperationException($"{path} is empty.");
    }
}
