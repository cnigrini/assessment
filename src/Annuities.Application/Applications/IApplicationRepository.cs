using Annuities.Domain.Applications;

namespace Annuities.Application.Applications;

public interface IApplicationRepository
{
    void Add(AnnuityApplication application);

    Task<AnnuityApplication?> GetAsync(Guid applicationId);

    // Applications not yet completed. With an adviser ID, only that adviser's.
    Task<List<AnnuityApplication>> ListInProgressAsync(string? adviserId);
}
