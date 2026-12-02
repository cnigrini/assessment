namespace Annuities.Domain.Common;

// Business days are Monday to Friday, excluding public holidays. The holiday dates come from configuration.
public sealed class BusinessCalendar(IEnumerable<DateOnly> publicHolidays)
{
    private readonly HashSet<DateOnly> _publicHolidays = [.. publicHolidays];

    public bool IsBusinessDay(DateOnly date)
    {
        var isWeekend = date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday;
        return !isWeekend && !_publicHolidays.Contains(date);
    }

    public DateOnly OnOrBeforeBusinessDay(DateOnly date)
    {
        while (!IsBusinessDay(date))
        {
            date = date.AddDays(-1);
        }

        return date;
    }

    public DateOnly SubtractBusinessDays(DateOnly date, int businessDays)
    {
        while (businessDays > 0)
        {
            date = date.AddDays(-1);
            if (IsBusinessDay(date))
            {
                businessDays--;
            }
        }

        return date;
    }

    // E.g. n = 1 is the last business day of the month, n = 3 the third-last.
    public DateOnly NthLastBusinessDay(int year, int month, int n)
    {
        var date = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        var found = 0;

        while (true)
        {
            if (IsBusinessDay(date))
            {
                found++;
                if (found == n)
                {
                    return date;
                }
            }

            date = date.AddDays(-1);
        }
    }
}
