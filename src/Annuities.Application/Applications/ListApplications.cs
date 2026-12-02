using Annuities.Application.Abstractions;
using Annuities.Domain.Applications;

namespace Annuities.Application.Applications;

// The applications still being worked on. An adviser sees only their own; an administrator sees all.
public sealed class ListApplicationsInProgressHandler(IApplicationRepository applications, ICurrentUser currentUser)
{
    public Task<List<AnnuityApplication>> HandleAsync()
    {
        return applications.ListInProgressAsync(currentUser.IsAdviser ? currentUser.UserId : null);
    }
}
