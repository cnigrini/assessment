using Annuities.Application.Applications;
using Annuities.Application.Quotation;
using Annuities.Domain.Applications;
using Annuities.Domain.Common;

namespace Annuities.Application.Tests;

// The landing page lists the user's applications in progress and plans.
public class WorkListTests
{
    private static readonly Person Jane = new("Jane Doe", "6106155000080", new DateOnly(1961, 6, 15));
    private static readonly FakeCurrentUser OtherAdviser = new("adviser-2", isAdviser: true);
    private static readonly FakeCurrentUser Administrator = new("admin-1", isAdviser: false);

    [Fact]
    public async Task An_adviser_sees_only_their_own_applications_in_progress_and_an_administrator_sees_all()
    {
        var platform = new TestPlatform(new DateOnly(2026, 12, 1));
        var application = await Capture(platform);

        (await platform.ListApplicationsInProgress().HandleAsync()).ShouldHaveSingleItem().Id.ShouldBe(application.Id);

        platform.User = OtherAdviser;
        (await platform.ListApplicationsInProgress().HandleAsync()).ShouldBeEmpty();

        platform.User = Administrator;
        (await platform.ListApplicationsInProgress().HandleAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Once_the_plan_is_activated_it_is_listed_as_a_plan_not_as_an_application()
    {
        var platform = new TestPlatform(new DateOnly(2026, 12, 1));
        var application = await Capture(platform);
        await platform.CompleteEveryRequirement(application);

        await platform.RecordFundsCleared().HandleAsync(application.Id, new DateOnly(2026, 12, 1));

        (await platform.ListApplicationsInProgress().HandleAsync()).ShouldBeEmpty();
        (await platform.ListPlans().HandleAsync()).ShouldHaveSingleItem().Id.ShouldBe(application.PlanId!.Value);

        platform.User = OtherAdviser;
        (await platform.ListPlans().HandleAsync()).ShouldBeEmpty();
    }

    private static async Task<AnnuityApplication> Capture(TestPlatform platform)
    {
        var quote = await platform.CreateQuote().HandleAsync(new CreateQuoteCommand("PLAN-29", 1_000_000, 0.02m, [Jane.DateOfBirth]));
        return (await platform.CaptureApplication().HandleAsync(new CaptureApplicationCommand(quote.Id, Jane.IdNumber, [Jane])))!;
    }
}
