using Annuities.Application.Abstractions;
using Annuities.Domain.Applications;

namespace Annuities.Application.Applications;

// Records the annuitant's tax number, which completes the TAX_NUMBER requirement.
public sealed class RecordTaxNumberHandler(
    IApplicationRepository applications,
    PlanActivation planActivation,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    TimeProvider time)
{
    // Returns null if the application does not exist.
    public async Task<AnnuityApplication?> HandleAsync(Guid applicationId, string taxNumber)
    {
        var application = await applications.GetAsync(applicationId);
        if (application is null)
        {
            return null;
        }

        application.RecordTaxNumber(taxNumber, time.Today());

        // The tax number is personal information, so it is not copied into the audit trail.
        auditLog.Record("TaxNumberRecorded", nameof(AnnuityApplication), application.Id, new { applicationId });

        await planActivation.ActivateIfReadyAsync(application);

        await unitOfWork.SaveChangesAsync();
        return application;
    }
}
