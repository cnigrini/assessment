using Annuities.Domain.Common;

namespace Annuities.Domain.Tests;

// South African public holidays used by the tests. In the application these come from configuration.
public static class TestCalendar
{
    public static readonly BusinessCalendar Instance = new(
    [
        new DateOnly(2026, 12, 16), // Day of Reconciliation
        new DateOnly(2026, 12, 25), // Christmas Day
        new DateOnly(2026, 12, 26), // Day of Goodwill
        new DateOnly(2027, 1, 1),   // New Year's Day
        new DateOnly(2027, 3, 22),  // Human Rights Day (observed)
        new DateOnly(2027, 3, 26),  // Good Friday
        new DateOnly(2027, 3, 29),  // Family Day
        new DateOnly(2027, 4, 27),  // Freedom Day
        new DateOnly(2027, 9, 24),  // Heritage Day
    ]);
}
