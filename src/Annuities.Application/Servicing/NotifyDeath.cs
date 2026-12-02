using Annuities.Application.Abstractions;
using Annuities.Application.AnnuityAdministration;
using Annuities.Application.Messages;
using Annuities.Domain.Common;
using Annuities.Domain.Servicing;

namespace Annuities.Application.Servicing;

public sealed record NotifyDeathCommand(Guid PlanId, string PersonIdNumber, DateOnly DateOfDeath, string ReportedBy, string Channel);

public sealed class NotifyDeathHandler(
    IPlanRepository plans,
    IDeathNotificationRepository notifications,
    IOutbox outbox,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    TimeProvider time)
{
    // Returns null if the plan does not exist.
    public async Task<DeathNotification?> HandleAsync(NotifyDeathCommand command)
    {
        var plan = await plans.GetAsync(command.PlanId);
        if (plan is null)
        {
            return null;
        }

        if (await notifications.ExistsAsync(command.PlanId, command.PersonIdNumber))
        {
            throw new BusinessRuleException("DEATH_ALREADY_NOTIFIED", "This death has already been notified.");
        }

        var notification = DeathNotification.Record(
            plan, command.PersonIdNumber, command.DateOfDeath, time.Today(), command.ReportedBy, command.Channel);

        notifications.Add(notification);
        auditLog.Record("DeathNotified", nameof(DeathNotification), notification.Id, new { command.PlanId, command.DateOfDeath, command.ReportedBy, command.Channel });

        // Payments stops what is due after the date of death as soon as it receives this.
        outbox.PublishEvent(LifeDeathNotified.MessageType, new LifeDeathNotified(
            plan.Id, notification.PersonIdNumber, notification.DateOfDeath, notification.NotifiedOn));

        await unitOfWork.SaveChangesAsync();
        return notification;
    }
}
