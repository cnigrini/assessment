using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Annuities.Infrastructure.External;
using Annuities.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Annuities.IntegrationTests;

// A payment run in the API queues each payment; the Worker sends it to the simulated bank.
// Runs are once per month for every plan, so each test runs its own month after the plan's inception.
[Trait("Category", "Integration")]
[Collection(ApiCollection.Name)]
public class PaymentApiTests(ApiFactory api)
{
    [Fact]
    public async Task Income_is_taxed_sent_to_the_bank_and_confirmed_as_paid()
    {
        var adviser = await api.ClientFor("adviser1");
        var administrator = await api.ClientFor("admin1");
        var plan = await PlanWithBankAccount(adviser, administrator, "1234567890");

        await StartRun(administrator, MonthAfterInception(plan, 0));

        var payment = await WaitForPayment(adviser, plan, status => status != "Queued");
        payment.GetProperty("status").GetString().ShouldBe("Sent");
        payment.GetProperty("grossIncome").GetDecimal().ShouldBe(IncomeAnnuity(plan));
        payment.GetProperty("netIncome").GetDecimal().ShouldBe(
            payment.GetProperty("grossIncome").GetDecimal() - payment.GetProperty("tax").GetDecimal());

        var confirmed = await administrator.PostAsJsonAsync($"/payments/{payment.GetProperty("paymentReference").GetString()}/bank-outcome", new { paid = true });
        (await confirmed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString().ShouldBe("Paid");
    }

    [Fact]
    public async Task A_rejected_payment_fails_and_a_bank_timeout_leaves_the_outcome_unknown()
    {
        var adviser = await api.ClientFor("adviser1");
        var administrator = await api.ClientFor("admin1");
        var rejected = await PlanWithBankAccount(adviser, administrator, "1234560000");
        var timedOut = await PlanWithBankAccount(adviser, administrator, "1234569999");

        await StartRun(administrator, MonthAfterInception(rejected, 1));

        var failed = await WaitForPayment(adviser, rejected, status => status != "Queued");
        failed.GetProperty("status").GetString().ShouldBe("Failed");
        failed.GetProperty("failureReason").GetString().ShouldBe("Account closed");

        var unknown = await WaitForPayment(adviser, timedOut, status => status != "Queued");
        unknown.GetProperty("status").GetString().ShouldBe("OutcomeUnknown");
    }

    [Fact]
    public async Task A_dispatch_message_delivered_twice_does_not_send_the_payment_again()
    {
        var adviser = await api.ClientFor("adviser1");
        var administrator = await api.ClientFor("admin1");
        var plan = await PlanWithBankAccount(adviser, administrator, "1234567890");

        await StartRun(administrator, MonthAfterInception(plan, 2));
        var reference = (await WaitForPayment(adviser, plan, status => status == "Sent")).GetProperty("paymentReference").GetString()!;

        // As if the relay stopped after publishing but before saving: the dispatch message is published again.
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AnnuitiesDbContext>();
            var published = await db.OutboxMessages.ToListAsync();
            published.Single(message => message.Payload.Contains(reference)).PublishedAt = null;
            await db.SaveChangesAsync();
        }

        // The duplicate is queued ahead of the next month's payment, so once that one is sent, the duplicate has been handled.
        var nextMonth = MonthAfterInception(plan, 3);
        await StartRun(administrator, nextMonth);
        await WaitForPayment(adviser, plan, status => status == "Sent", nextMonth);

        api.WorkerServices.GetRequiredService<SimulatedBank>().Received[reference].ShouldBe(1);
    }

    [Fact]
    public async Task Starting_a_month_that_was_already_run_says_so_and_creates_nothing()
    {
        var adviser = await api.ClientFor("adviser1");
        var administrator = await api.ClientFor("admin1");
        var plan = await PlanWithBankAccount(adviser, administrator, "1234567890");
        var month = MonthAfterInception(plan, 5);

        var first = await (await administrator.PostAsJsonAsync("/payment-runs", new { year = month.Year, month = month.Month })).Content.ReadFromJsonAsync<JsonElement>();
        var second = await (await administrator.PostAsJsonAsync("/payment-runs", new { year = month.Year, month = month.Month })).Content.ReadFromJsonAsync<JsonElement>();

        first.GetProperty("startedNow").GetBoolean().ShouldBeTrue();
        second.GetProperty("startedNow").GetBoolean().ShouldBeFalse();
        // The same run: PostgreSQL keeps the time to the microsecond, so compare to the millisecond.
        DateTimeOffset.Parse(second.GetProperty("runAt").GetString()!)
            .ShouldBe(DateTimeOffset.Parse(first.GetProperty("runAt").GetString()!), TimeSpan.FromMilliseconds(1));
        second.GetProperty("instructionCount").GetInt32().ShouldBe(first.GetProperty("instructionCount").GetInt32());
    }

    [Fact]
    public async Task A_bank_account_in_someone_elses_name_is_rejected()
    {
        var adviser = await api.ClientFor("adviser1");
        var administrator = await api.ClientFor("admin1");
        var plan = await TestPlans.ActivateAsync(api, adviser);
        await TestPlans.WaitForAsync(adviser, $"/plans/{plan.GetProperty("id").GetGuid()}/payments");

        var response = await administrator.PostAsJsonAsync($"/plans/{plan.GetProperty("id").GetGuid()}/bank-account", new
        {
            accountHolder = "Someone Else",
            accountNumber = "1234567890",
            branchCode = "250655",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("ACCOUNT_NOT_IN_ANNUITANTS_NAME");
    }

    private async Task<JsonElement> PlanWithBankAccount(HttpClient adviser, HttpClient administrator, string accountNumber)
    {
        var plan = await TestPlans.ActivateAsync(api, adviser);
        await TestPlans.WaitForAsync(adviser, $"/plans/{plan.GetProperty("id").GetGuid()}/payments");

        var response = await administrator.PostAsJsonAsync($"/plans/{plan.GetProperty("id").GetGuid()}/bank-account", new
        {
            accountHolder = "Jane Doe",
            accountNumber,
            branchCode = "250655",
        });
        response.EnsureSuccessStatusCode();

        return plan;
    }

    private static async Task StartRun(HttpClient administrator, DateOnly month)
    {
        var response = await administrator.PostAsJsonAsync("/payment-runs", new { year = month.Year, month = month.Month });
        response.EnsureSuccessStatusCode();
    }

    private static async Task<JsonElement> WaitForPayment(HttpClient adviser, JsonElement plan, Func<string, bool> statusIsReady, DateOnly? dueMonth = null)
    {
        var month = dueMonth ?? DateOnly.MinValue;

        bool IsThePayment(JsonElement payment) =>
            dueMonth is null || DateOnly.Parse(payment.GetProperty("dueMonth").GetString()!) == month;

        var payments = await TestPlans.WaitForAsync(adviser, $"/plans/{plan.GetProperty("id").GetGuid()}/payments", body =>
            body.GetProperty("payments").EnumerateArray().Any(payment =>
                IsThePayment(payment) && statusIsReady(payment.GetProperty("status").GetString()!)));

        return payments.GetProperty("payments").EnumerateArray().Last(IsThePayment);
    }

    private static DateOnly MonthAfterInception(JsonElement plan, int months)
    {
        return DateOnly.Parse(plan.GetProperty("inceptionDate").GetString()!).AddMonths(months);
    }

    private static decimal IncomeAnnuity(JsonElement plan)
    {
        return plan.GetProperty("covers").EnumerateArray()
            .Single(cover => cover.GetProperty("type").GetString() == "IncomeAnnuity")
            .GetProperty("monthlyAmount").GetDecimal();
    }
}
