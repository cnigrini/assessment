using Annuities.Application.Abstractions;
using Annuities.Domain.Applications;

namespace Annuities.Application.Applications;

public sealed class GetApplicationHandler(IApplicationRepository applications, ICurrentUser currentUser)
{
    // Advisers may only see their own applications. Another adviser's application is treated as not found.
    public async Task<AnnuityApplication?> HandleAsync(Guid applicationId)
    {
        var application = await applications.GetAsync(applicationId);

        if (application is null || (currentUser.IsAdviser && application.AdviserId != currentUser.UserId))
        {
            return null;
        }

        return application;
    }
}
