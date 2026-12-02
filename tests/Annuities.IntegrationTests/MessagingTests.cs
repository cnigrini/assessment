using Annuities.Infrastructure.Messaging;
using Annuities.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;

namespace Annuities.IntegrationTests;

// policy.incepted travels from the API's outbox, through RabbitMQ, to the Remuneration consumer in the Worker.
[Trait("Category", "Integration")]
[Collection(ApiCollection.Name)]
public class MessagingTests(ApiFactory api)
{
    [Fact]
    public async Task Activating_a_plan_records_the_advisers_remuneration()
    {
        var adviser = await api.ClientFor("adviser1");

        var plan = await TestPlans.ActivateAsync(api, adviser);
        var remuneration = await TestPlans.WaitForAsync(adviser, $"/plans/{PlanId(plan)}/remuneration");

        remuneration.GetProperty("initialCommission").GetDecimal().ShouldBeGreaterThan(0);
        remuneration.GetProperty("dif").GetDecimal().ShouldBe(12_000);
        remuneration.GetProperty("score").GetDecimal().ShouldBe(11_000);
    }

    [Fact]
    public async Task A_message_published_twice_is_only_applied_once()
    {
        var adviser = await api.ClientFor("adviser1");
        var firstPlanId = PlanId(await TestPlans.ActivateAsync(api, adviser));
        await TestPlans.WaitForAsync(adviser, $"/plans/{firstPlanId}/remuneration");

        // As if the relay stopped after publishing but before saving: the message is published again.
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AnnuitiesDbContext>();
            var published = await db.OutboxMessages.ToListAsync();
            published.Single(message => message.Payload.Contains(firstPlanId.ToString())).PublishedAt = null;
            await db.SaveChangesAsync();
        }

        // Messages are handled in order, so once the next plan's remuneration exists, the duplicate has been handled.
        var secondPlanId = PlanId(await TestPlans.ActivateAsync(api, adviser));
        await TestPlans.WaitForAsync(adviser, $"/plans/{secondPlanId}/remuneration");

        await using (var scope = api.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AnnuitiesDbContext>();
            (await db.Remunerations.CountAsync(remuneration => remuneration.PlanId == firstPlanId)).ShouldBe(1);
        }

        // Without the inbox, the duplicate would fail on the unique plan index, be retried until the
        // delivery limit and then be dead-lettered. Give that time to happen, then check it did not.
        await Task.Delay(TimeSpan.FromSeconds(3));
        await using var channel = await api.WorkerServices.GetRequiredService<IConnection>().CreateChannelAsync();
        (await channel.MessageCountAsync(RabbitMqTopology.RemunerationQueue)).ShouldBe(0u);
        (await channel.MessageCountAsync(RabbitMqTopology.DeadLetterQueue)).ShouldBe(0u);
    }

    private static Guid PlanId(System.Text.Json.JsonElement plan) => plan.GetProperty("id").GetGuid();
}
