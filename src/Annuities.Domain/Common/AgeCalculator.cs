namespace Annuities.Domain.Common;

public static class AgeCalculator
{
    public static int AgeLastBirthday(DateOnly dateOfBirth, DateOnly onDate)
    {
        var age = onDate.Year - dateOfBirth.Year;

        // Not had this year's birthday yet.
        if (onDate.Month < dateOfBirth.Month || (onDate.Month == dateOfBirth.Month && onDate.Day < dateOfBirth.Day))
        {
            age--;
        }

        return age;
    }

    public static int AgeNextBirthday(DateOnly dateOfBirth, DateOnly onDate)
    {
        return AgeLastBirthday(dateOfBirth, onDate) + 1;
    }
}
