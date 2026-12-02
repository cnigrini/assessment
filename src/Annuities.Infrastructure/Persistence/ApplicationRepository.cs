using Annuities.Application.Applications;
using Annuities.Domain.Applications;
using Microsoft.EntityFrameworkCore;

namespace Annuities.Infrastructure.Persistence;

public sealed class ApplicationRepository(AnnuitiesDbContext db) : IApplicationRepository
{
    public void Add(AnnuityApplication application)
    {
        db.Applications.Add(application);
    }

    public Task<AnnuityApplication?> GetAsync(Guid applicationId)
    {
        return db.Applications.SingleOrDefaultAsync(application => application.Id == applicationId);
    }

    public Task<List<AnnuityApplication>> ListInProgressAsync(string? adviserId)
    {
        return db.Applications
            .Where(application => application.Status != ApplicationStatus.Completed)
            .Where(application => adviserId == null || application.AdviserId == adviserId)
            .OrderBy(application => application.Status)
            .ThenBy(application => application.Id)
            .ToListAsync();
    }
}
