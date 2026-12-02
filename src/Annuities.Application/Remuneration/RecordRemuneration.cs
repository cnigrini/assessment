using Annuities.Application.Abstractions;
using Annuities.Application.Messages;
using Annuities.Domain.Remuneration;

namespace Annuities.Application.Remuneration;

// Remuneration's reaction to policy.incepted: work out the commission, DIF and Score for the plan.
public sealed class RecordRemunerationHandler(
    IProductCatalogue catalogue,
    IRemunerationRepository remunerations,
    IInbox inbox,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork)
{
    private const string Consumer = "remuneration";

    public async Task HandleAsync(Guid messageId, PolicyIncepted message)
    {
        // The same message can arrive twice. If it was handled before, there is nothing more to do.
        if (await inbox.HasHandledAsync(messageId, Consumer))
        {
            return;
        }

        var product = catalogue.GetProduct(message.ProductCode);
        var remuneration = PlanRemuneration.Calculate(
            message.PlanId,
            message.AdviserId,
            message.InceptionDate,
            message.PurchaseAmount,
            message.CplcMonthlyPremium,
            message.YoungestAgeAtInception,
            product.Commission);

        remunerations.Add(remuneration);
        inbox.MarkHandled(messageId, Consumer);
        auditLog.Record("RemunerationRecorded", nameof(PlanRemuneration), remuneration.Id, new { message.PlanId, remuneration.Commission, remuneration.Production });

        await unitOfWork.SaveChangesAsync();
    }
}
