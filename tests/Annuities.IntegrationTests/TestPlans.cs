using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Annuities.IntegrationTests;

// Shared steps for tests that need an active plan.
public static class TestPlans
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);
    private static readonly DateOnly DateOfBirth = Today.AddYears(-65);

    // Quote, apply, complete every requirement and clear the funds. Returns the plan.
    public static async Task<JsonElement> ActivateAsync(ApiFactory api, HttpClient adviser)
    {
        var administrator = await api.ClientFor("admin1");

        var quote = await (await adviser.PostAsJsonAsync("/quotes", new
        {
            productCode = "PLAN-29",
            purchaseAmount = 1_000_000m,
            adviserFeeRate = 0.02m,
            livesDatesOfBirth = new[] { DateOfBirth },
        })).Content.ReadFromJsonAsync<JsonElement>();

        var application = await (await adviser.PostAsJsonAsync("/applications", new
        {
            quoteId = quote.GetProperty("id").GetGuid(),
            ownerIdNumber = "6106155000080",
            lives = new[] { new { fullName = "Jane Doe", idNumber = "6106155000080", dateOfBirth = DateOfBirth } },
        })).Content.ReadFromJsonAsync<JsonElement>();
        var applicationId = application.GetProperty("id").GetGuid();

        await CompleteRequirementsAsync(administrator, application);

        var cleared = await administrator.PostAsJsonAsync($"/applications/{applicationId}/funds-cleared", new { clearedOn = Today });
        var planId = (await cleared.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("planId").GetGuid();

        return await (await adviser.GetAsync($"/plans/{planId}")).Content.ReadFromJsonAsync<JsonElement>();
    }

    // The tax number is recorded with its value; every other requirement is ticked off.
    public static async Task CompleteRequirementsAsync(HttpClient administrator, JsonElement application)
    {
        var applicationId = application.GetProperty("id").GetGuid();

        foreach (var requirement in application.GetProperty("requirements").EnumerateArray())
        {
            var response = requirement.GetProperty("type").GetString() == "TAX_NUMBER"
                ? await administrator.PostAsJsonAsync($"/applications/{applicationId}/tax-number", new { taxNumber = "0123456789" })
                : await administrator.PostAsync($"/applications/{applicationId}/requirements/{requirement.GetProperty("id").GetGuid()}/complete", null);

            response.EnsureSuccessStatusCode();
        }
    }

    // The Worker reacts shortly after the API, so keep asking until the answer is there.
    public static async Task<JsonElement> WaitForAsync(HttpClient client, string url, Func<JsonElement, bool>? isReady = null)
    {
        for (var attempt = 0; attempt < 60; attempt++)
        {
            var response = await client.GetAsync(url);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var body = await response.Content.ReadFromJsonAsync<JsonElement>();
                if (isReady is null || isReady(body))
                {
                    return body;
                }
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500));
        }

        throw new TimeoutException($"{url} was not ready in time.");
    }
}
