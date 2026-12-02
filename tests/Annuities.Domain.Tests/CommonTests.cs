using Annuities.Domain.Common;

namespace Annuities.Domain.Tests;

public class MoneyTests
{
    [Theory]
    [InlineData(3046.525, 3046.53)]
    [InlineData(51141.995, 51142.00)]
    [InlineData(311.664, 311.66)]
    public void Rounds_to_the_nearest_cent(decimal amount, decimal expected)
    {
        Money.Round(amount).ShouldBe(expected);
    }
}

public class AgeCalculatorTests
{
    [Theory]
    [InlineData("1961-03-15", "2027-03-14", 65)]
    [InlineData("1961-03-15", "2027-03-15", 66)]
    [InlineData("1960-02-29", "2027-02-28", 66)]
    [InlineData("1960-02-29", "2027-03-01", 67)]
    public void Age_last_birthday(string dateOfBirth, string onDate, int expected)
    {
        AgeCalculator.AgeLastBirthday(DateOnly.Parse(dateOfBirth), DateOnly.Parse(onDate)).ShouldBe(expected);
    }

    [Fact]
    public void Age_next_birthday_is_one_more_than_age_last_birthday()
    {
        AgeCalculator.AgeNextBirthday(new DateOnly(1961, 3, 15), new DateOnly(2027, 3, 14)).ShouldBe(66);
    }
}

public class BusinessCalendarTests
{
    private readonly BusinessCalendar _calendar = TestCalendar.Instance;

    [Fact]
    public void Weekends_and_public_holidays_are_not_business_days()
    {
        _calendar.IsBusinessDay(new DateOnly(2026, 12, 25)).ShouldBeFalse(); // Christmas Day
        _calendar.IsBusinessDay(new DateOnly(2026, 12, 27)).ShouldBeFalse(); // Sunday
        _calendar.IsBusinessDay(new DateOnly(2026, 12, 28)).ShouldBeTrue();  // Monday
    }

    [Fact]
    public void Moves_back_to_the_previous_business_day()
    {
        _calendar.OnOrBeforeBusinessDay(new DateOnly(2026, 12, 25)).ShouldBe(new DateOnly(2026, 12, 24));
        _calendar.OnOrBeforeBusinessDay(new DateOnly(2026, 12, 24)).ShouldBe(new DateOnly(2026, 12, 24));
    }

    [Fact]
    public void Subtracts_business_days()
    {
        _calendar.SubtractBusinessDays(new DateOnly(2026, 12, 24), 2).ShouldBe(new DateOnly(2026, 12, 22));
        _calendar.SubtractBusinessDays(new DateOnly(2026, 12, 28), 1).ShouldBe(new DateOnly(2026, 12, 24));
    }

    [Fact]
    public void Finds_the_nth_last_business_day_of_a_month()
    {
        _calendar.NthLastBusinessDay(2026, 12, 1).ShouldBe(new DateOnly(2026, 12, 31));
        _calendar.NthLastBusinessDay(2026, 12, 3).ShouldBe(new DateOnly(2026, 12, 29));
    }
}
