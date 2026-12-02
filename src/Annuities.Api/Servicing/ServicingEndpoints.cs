using Annuities.Api.Auth;
using Annuities.Application.Servicing;
using Annuities.Domain.Servicing;

namespace Annuities.Api.Servicing;

public sealed record DeathNotificationRequest(string PersonIdNumber, DateOnly DateOfDeath, string ReportedBy, string Channel);

public sealed record DeathNotificationResponse(
    Guid Id,
    Guid PlanId,
    string PersonIdNumber,
    DateOnly DateOfDeath,
    DateOnly NotifiedOn,
    string ReportedBy,
    string Channel)
{
    public static DeathNotificationResponse From(DeathNotification notification)
    {
        return new DeathNotificationResponse(
            notification.Id,
            notification.PlanId,
            notification.PersonIdNumber,
            notification.DateOfDeath,
            notification.NotifiedOn,
            notification.ReportedBy,
            notification.Channel);
    }
}

public static class ServicingEndpoints
{
    public static void MapServicingEndpoints(this WebApplication app)
    {
        app.MapPost("/plans/{planId:guid}/death-notifications", NotifyDeath).RequireAuthorization(Policies.Administrator);
    }

    private static async Task<IResult> NotifyDeath(Guid planId, DeathNotificationRequest request, NotifyDeathHandler handler)
    {
        var notification = await handler.HandleAsync(
            new NotifyDeathCommand(planId, request.PersonIdNumber, request.DateOfDeath, request.ReportedBy, request.Channel));

        return notification is null
            ? Results.NotFound()
            : Results.Created($"/plans/{planId}/death-notifications/{notification.Id}", DeathNotificationResponse.From(notification));
    }
}
