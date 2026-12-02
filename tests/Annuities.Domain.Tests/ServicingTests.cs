using Annuities.Domain.AnnuityAdministration;
using Annuities.Domain.Applications;
using Annuities.Domain.Common;
using Annuities.Domain.Servicing;

namespace Annuities.Domain.Tests;

public class DeathNotificationTests
{
    private static readonly Person Jane = new("Jane Doe", "6106155000080", new DateOnly(1961, 6, 15));

    [Fact]
    public void A_death_is_recorded_for_a_life_on_the_plan()
    {
        var notification = DeathNotification.Record(PlanFor(Jane), Jane.IdNumber, new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 12), "Spouse", "Call centre");

        notification.DateOfDeath.ShouldBe(new DateOnly(2027, 3, 10));
        notification.NotifiedOn.ShouldBe(new DateOnly(2027, 3, 12));
        notification.ReportedBy.ShouldBe("Spouse");
    }

    [Fact]
    public void The_person_must_be_one_of_the_lives_on_the_plan()
    {
        Should.Throw<BusinessRuleException>(() =>
            DeathNotification.Record(PlanFor(Jane), "someone-else", new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 12), "Spouse", "Email"))
            .Code.ShouldBe("LIFE_NOT_ON_PLAN");
    }

    [Fact]
    public void The_date_of_death_cannot_be_after_the_notification()
    {
        Should.Throw<BusinessRuleException>(() =>
            DeathNotification.Record(PlanFor(Jane), Jane.IdNumber, new DateOnly(2027, 3, 13), new DateOnly(2027, 3, 12), "Spouse", "Email"))
            .Code.ShouldBe("DATE_OF_DEATH_IN_FUTURE");
    }

    private static Plan PlanFor(Person life)
    {
        var quote = TestQuotes.Priced([life.DateOfBirth]);
        return Plan.Activate(AnnuityApplication.Capture(quote, [life], []), quote, new DateOnly(2027, 1, 1));
    }
}
