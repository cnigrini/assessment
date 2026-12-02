using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Annuities.IntegrationTests;

[Trait("Category", "Integration")]
[Collection(ApiCollection.Name)]
public class ApplicationApiTests(ApiFactory api)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);
    private static readonly DateOnly DateOfBirth = Today.AddYears(-65);

    [Fact]
    public async Task From_quote_to_an_in_force_plan()
    {
        var adviser = await api.ClientFor("adviser1");
        var administrator = await api.ClientFor("admin1");
        var application = await CaptureApplication(adviser);

        await TestPlans.CompleteRequirementsAsync(administrator, application);

        var cleared = await administrator.PostAsJsonAsync($"/applications/{Id(application)}/funds-cleared", new { clearedOn = Today });
        var completedApplication = await cleared.Content.ReadFromJsonAsync<JsonElement>();
        completedApplication.GetProperty("status").GetString().ShouldBe("Completed");

        var plan = await (await adviser.GetAsync($"/plans/{completedApplication.GetProperty("planId").GetGuid()}")).Content.ReadFromJsonAsync<JsonElement>();
        plan.GetProperty("status").GetString().ShouldBe("InForce");
        plan.GetProperty("scheduleIssuedOn").GetString().ShouldBe(Today.ToString("yyyy-MM-dd"));
        DateOnly.Parse(plan.GetProperty("inceptionDate").GetString()!).Day.ShouldBe(1);
        plan.GetProperty("covers").GetArrayLength().ShouldBe(3);
    }

    [Fact]
    public async Task Funds_after_the_quote_expires_need_a_new_quote_before_the_plan_starts()
    {
        var adviser = await api.ClientFor("adviser1");
        var administrator = await api.ClientFor("admin1");
        var application = await CaptureApplication(adviser);

        await TestPlans.CompleteRequirementsAsync(administrator, application);

        var cleared = await administrator.PostAsJsonAsync($"/applications/{Id(application)}/funds-cleared", new { clearedOn = Today.AddDays(10) });
        (await cleared.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString().ShouldBe("RequoteRequired");

        var accepted = await adviser.PostAsync($"/applications/{Id(application)}/accept-new-quote", null);
        accepted.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await accepted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString().ShouldBe("Completed");
    }

    [Fact]
    public async Task Only_an_administrator_records_requirements_and_funds()
    {
        var adviser = await api.ClientFor("adviser1");
        var application = await CaptureApplication(adviser);

        var response = await adviser.PostAsJsonAsync($"/applications/{Id(application)}/funds-cleared", new { clearedOn = Today });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_adviser_lists_only_their_own_plans_and_the_administrator_lists_all()
    {
        var adviser1 = await api.ClientFor("adviser1");
        var adviser2 = await api.ClientFor("adviser2");
        var administrator = await api.ClientFor("admin1");
        var planId = (await TestPlans.ActivateAsync(api, adviser1)).GetProperty("id").GetGuid();

        (await PlanIds(adviser1)).ShouldContain(planId);
        (await PlanIds(adviser2)).ShouldNotContain(planId);
        (await PlanIds(administrator)).ShouldContain(planId);
    }

    private static async Task<List<Guid>> PlanIds(HttpClient client)
    {
        var plans = await client.GetFromJsonAsync<JsonElement>("/plans");
        return plans.EnumerateArray().Select(plan => plan.GetProperty("id").GetGuid()).ToList();
    }

    [Fact]
    public async Task A_tax_number_that_is_not_ten_digits_is_rejected()
    {
        var adviser = await api.ClientFor("adviser1");
        var administrator = await api.ClientFor("admin1");
        var application = await CaptureApplication(adviser);

        var response = await administrator.PostAsJsonAsync($"/applications/{Id(application)}/tax-number", new { taxNumber = "12345" });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("INVALID_TAX_NUMBER");
    }

    private static async Task<JsonElement> CaptureApplication(HttpClient adviser)
    {
        var quoteResponse = await adviser.PostAsJsonAsync("/quotes", new
        {
            productCode = "PLAN-29",
            purchaseAmount = 1_000_000m,
            adviserFeeRate = 0.02m,
            livesDatesOfBirth = new[] { DateOfBirth },
        });
        var quote = await quoteResponse.Content.ReadFromJsonAsync<JsonElement>();

        var response = await adviser.PostAsJsonAsync("/applications", new
        {
            quoteId = Id(quote),
            ownerIdNumber = "6106155000080",
            lives = new[] { new { fullName = "Jane Doe", idNumber = "6106155000080", dateOfBirth = DateOfBirth } },
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static Guid Id(JsonElement json) => json.GetProperty("id").GetGuid();
}
