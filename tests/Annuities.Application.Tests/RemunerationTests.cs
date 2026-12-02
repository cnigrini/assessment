using Annuities.Application.Messages;

namespace Annuities.Application.Tests;

public class RemunerationTests
{
    // The brief's commission example: a monthly life cover premium of R4,447.13 and a younger life aged 65 next birthday.
    private static readonly PolicyIncepted Incepted = new(
        Guid.NewGuid(), "PLAN-29", "adviser-1", new DateOnly(2027, 1, 1),
        PurchaseAmount: 1_000_000, CplcMonthlyPremium: 4_447.13m, GrossMonthlyIncome: 5_000,
        YoungestAgeAtInception: 65, AnnuitantDateOfBirth: new DateOnly(1962, 3, 10), AnnuitantName: "Jane Doe");

    [Fact]
    public async Task Policy_incepted_records_the_commission_dif_and_score()
    {
        var platform = new TestPlatform(new DateOnly(2026, 12, 3));

        await platform.RecordRemuneration().HandleAsync(Guid.NewGuid(), Incepted);

        var remuneration = platform.Remunerations.Remunerations.ShouldHaveSingleItem();
        remuneration.PlanId.ShouldBe(Incepted.PlanId);
        remuneration.Commission.InitialCommission.ShouldBe(24_548.16m);
        remuneration.Commission.SecondYearCommission.ShouldBe(8_182.72m);
        remuneration.Production.Dif.ShouldBe(12_000);
        remuneration.Production.Score.ShouldBe(11_000);
        platform.UnitOfWork.Saves.ShouldBe(1);
    }

    [Fact]
    public async Task The_same_message_delivered_twice_is_only_handled_once()
    {
        var platform = new TestPlatform(new DateOnly(2026, 12, 3));
        var messageId = Guid.NewGuid();

        await platform.RecordRemuneration().HandleAsync(messageId, Incepted);
        await platform.RecordRemuneration().HandleAsync(messageId, Incepted);

        platform.Remunerations.Remunerations.Count.ShouldBe(1);
        platform.UnitOfWork.Saves.ShouldBe(1);
    }

    [Fact]
    public async Task An_adviser_cannot_see_another_advisers_remuneration()
    {
        var platform = new TestPlatform(new DateOnly(2026, 12, 3));
        await platform.RecordRemuneration().HandleAsync(Guid.NewGuid(), Incepted);

        platform.User = new FakeCurrentUser("adviser-2", isAdviser: true);

        (await platform.GetRemuneration().HandleAsync(Incepted.PlanId)).ShouldBeNull();
    }
}
