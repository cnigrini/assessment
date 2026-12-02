using Annuities.Domain.AnnuityAdministration;
using Annuities.Domain.Common;

namespace Annuities.Domain.Servicing;

// The death of one of the lives on a plan. Appendix A4: a death may be reported by anyone, through any channel.
public sealed class DeathNotification
{
    private DeathNotification()
    {
    }

    public Guid Id { get; private set; }

    public Guid PlanId { get; private set; }

    public string PersonIdNumber { get; private set; } = "";

    public DateOnly DateOfDeath { get; private set; }

    public DateOnly NotifiedOn { get; private set; }

    public string ReportedBy { get; private set; } = "";

    public string Channel { get; private set; } = "";

    public static DeathNotification Record(
        Plan plan,
        string personIdNumber,
        DateOnly dateOfDeath,
        DateOnly notifiedOn,
        string reportedBy,
        string channel)
    {
        if (!plan.Lives.Any(life => life.IdNumber == personIdNumber))
        {
            throw new BusinessRuleException("LIFE_NOT_ON_PLAN", "The person is not one of the lives on this plan.");
        }

        if (dateOfDeath > notifiedOn)
        {
            throw new BusinessRuleException("DATE_OF_DEATH_IN_FUTURE", "The date of death cannot be after the date it is notified.");
        }

        return new DeathNotification
        {
            Id = Guid.NewGuid(),
            PlanId = plan.Id,
            PersonIdNumber = personIdNumber,
            DateOfDeath = dateOfDeath,
            NotifiedOn = notifiedOn,
            ReportedBy = reportedBy,
            Channel = channel,
        };
    }
}
