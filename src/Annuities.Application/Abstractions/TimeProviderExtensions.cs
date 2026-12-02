namespace Annuities.Application.Abstractions;

public static class TimeProviderExtensions
{
    // Today's date in the platform's time zone (South Africa, assumption G2).
    public static DateOnly Today(this TimeProvider time)
    {
        return DateOnly.FromDateTime(time.GetLocalNow().DateTime);
    }
}
