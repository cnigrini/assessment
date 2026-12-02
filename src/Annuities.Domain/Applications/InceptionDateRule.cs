using Annuities.Domain.Common;

namespace Annuities.Domain.Applications;

// Appendix A2: the policy starts on the 1st of the month after funds have cleared and all requirements
// are met. If that happens in the last three business days of the month, it starts a month later.
public sealed class InceptionDateRule(BusinessCalendar calendar)
{
    private const int LateMonthBusinessDays = 3;

    public DateOnly InceptionDate(DateOnly requirementsMetOn)
    {
        var firstOfThisMonth = new DateOnly(requirementsMetOn.Year, requirementsMetOn.Month, 1);
        var startOfLateWindow = calendar.NthLastBusinessDay(requirementsMetOn.Year, requirementsMetOn.Month, LateMonthBusinessDays);

        if (requirementsMetOn >= startOfLateWindow)
        {
            return firstOfThisMonth.AddMonths(2);
        }

        return firstOfThisMonth.AddMonths(1);
    }
}
