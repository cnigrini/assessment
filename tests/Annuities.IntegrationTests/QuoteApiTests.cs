using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Annuities.Api.Auth;
using Annuities.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Annuities.IntegrationTests;

[Trait("Category", "Integration")]
[Collection(ApiCollection.Name)]
public class QuoteApiTests(ApiFactory api)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);

    [Fact]
    public async Task Only_a_signed_in_adviser_can_create_a_quote()
    {
        var anonymous = await api.CreateClient().PostAsJsonAsync("/quotes", Request(1_000_000, ageInYears: 65));
        var administrator = await (await api.ClientFor("admin1")).PostAsJsonAsync("/quotes", Request(1_000_000, ageInYears: 65));

        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        administrator.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_wrong_password_gets_no_token()
    {
        var response = await api.CreateClient().PostAsJsonAsync("/auth/token", new TokenRequest("adviser1", "wrong"));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task An_adviser_creates_a_priced_quote_and_reads_it_back()
    {
        var adviser = await api.ClientFor("adviser1");

        var created = await adviser.PostAsJsonAsync("/quotes", Request(1_000_000, ageInYears: 65));
        created.StatusCode.ShouldBe(HttpStatusCode.Created);

        var quote = await created.Content.ReadFromJsonAsync<JsonElement>();
        quote.GetProperty("status").GetString().ShouldBe("Valid");
        quote.GetProperty("expiryDate").GetString().ShouldBe(Today.AddDays(7).ToString("yyyy-MM-dd"));
        quote.GetProperty("pricing").GetProperty("grossMonthlyIncome").GetDecimal().ShouldBeGreaterThan(0);

        var read = await adviser.GetAsync(created.Headers.Location);
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Another_adviser_cannot_see_the_quote_but_an_administrator_can()
    {
        var created = await (await api.ClientFor("adviser1")).PostAsJsonAsync("/quotes", Request(1_000_000, ageInYears: 65));

        var otherAdviser = await (await api.ClientFor("adviser2")).GetAsync(created.Headers.Location);
        var administrator = await (await api.ClientFor("admin1")).GetAsync(created.Headers.Location);

        otherAdviser.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        administrator.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task An_ineligible_quote_returns_every_failed_rule()
    {
        var response = await (await api.ClientFor("adviser1")).PostAsJsonAsync("/quotes", Request(100_000, ageInYears: 40));

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        var codes = problem.GetProperty("errors").EnumerateArray().Select(error => error.GetProperty("code").GetString());
        codes.ShouldBe(["AGE_OUT_OF_RANGE", "BELOW_MINIMUM_PURCHASE"]);
    }

    [Fact]
    public async Task The_quote_and_its_audit_entry_are_saved_together()
    {
        var created = await (await api.ClientFor("adviser1")).PostAsJsonAsync("/quotes", Request(1_000_000, ageInYears: 65));
        var quoteId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AnnuitiesDbContext>();
        var entry = await db.AuditEntries.SingleAsync(audit => audit.RecordId == quoteId);

        entry.Action.ShouldBe("QuoteCreated");
        entry.Actor.ShouldBe("adviser1");
    }

    private static object Request(decimal purchaseAmount, int ageInYears)
    {
        return new
        {
            productCode = "PLAN-29",
            purchaseAmount,
            adviserFeeRate = 0.02m,
            livesDatesOfBirth = new[] { Today.AddYears(-ageInYears) },
        };
    }
}
