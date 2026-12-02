using Annuities.Application.Abstractions;
using Annuities.Domain.Applications;

namespace Annuities.Application.Applications;

public sealed class CompleteRequirementHandler(
    IApplicationRepository applications,
    PlanActivation planActivation,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    TimeProvider time)
{
    // Returns null if the application does not exist.
    public async Task<AnnuityApplication?> HandleAsync(Guid applicationId, Guid requirementId)
    {
        var application = await applications.GetAsync(applicationId);
        if (application is null)
        {
            return null;
        }

        application.CompleteRequirement(requirementId, time.Today());
        auditLog.Record("RequirementCompleted", nameof(AnnuityApplication), application.Id, new { requirementId });

        await planActivation.ActivateIfReadyAsync(application);

        await unitOfWork.SaveChangesAsync();
        return application;
    }
}
