using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Annuities.IntegrationTests;

// A death notified in the API reaches Payments through life.death-notified, and later runs pay nothing.
[Trait("Category", "Integration")]
[Collection(ApiCollection.Name)]
public class ServicingApiTests(ApiFactory api)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);

    [Fact]
    public async Task After_a_death_is_notified_no_further_income_is_paid()
    {
        var adviser = await api.ClientFor("adviser1");
        var administrator = await api.ClientFor("admin1");
        var plan = await TestPlans.ActivateAsync(api, adviser);
        var planId = plan.GetProperty("id").GetGuid();
        await TestPlans.WaitForAsync(adviser, $"/plans/{planId}/payments");
        await administrator.PostAsJsonAsync($"/plans/{planId}/bank-account", new { accountHolder = "Jane Doe", accountNumber = "1234567890", branchCode = "250655" });

        var notified = await administrator.PostAsJsonAsync($"/plans/{planId}/death-notifications", new
        {
            personIdNumber = "6106155000080",
            dateOfDeath = Today,
            reportedBy = "Spouse",
            channel = "Call centre",
        });
        notified.StatusCode.ShouldBe(HttpStatusCode.Created);

        // Payments has handled life.death-notified once the schedule shows the stop date.
        await TestPlans.WaitForAsync(adviser, $"/plans/{planId}/payments", body =>
            body.GetProperty("schedule").GetProperty("paymentsStopAfter").ValueKind != JsonValueKind.Null);

        var month = DateOnly.Parse(plan.GetProperty("inceptionDate").GetString()!).AddMonths(4);
        (await administrator.PostAsJsonAsync("/payment-runs", new { year = month.Year, month = month.Month })).EnsureSuccessStatusCode();

        var payments = await TestPlans.WaitForAsync(adviser, $"/plans/{planId}/payments");
        payments.GetProperty("payments").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task A_death_can_only_be_notified_for_a_life_on_the_plan()
    {
        var adviser = await api.ClientFor("adviser1");
        var administrator = await api.ClientFor("admin1");
        var planId = (await TestPlans.ActivateAsync(api, adviser)).GetProperty("id").GetGuid();

        var response = await administrator.PostAsJsonAsync($"/plans/{planId}/death-notifications", new
        {
            personIdNumber = "someone-else",
            dateOfDeath = Today,
            reportedBy = "Spouse",
            channel = "Email",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("LIFE_NOT_ON_PLAN");
    }

    [Fact]
    public async Task Only_an_administrator_records_a_death()
    {
        var adviser = await api.ClientFor("adviser1");
        var planId = (await TestPlans.ActivateAsync(api, adviser)).GetProperty("id").GetGuid();

        var response = await adviser.PostAsJsonAsync($"/plans/{planId}/death-notifications", new
        {
            personIdNumber = "6106155000080",
            dateOfDeath = Today,
            reportedBy = "Spouse",
            channel = "Email",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
