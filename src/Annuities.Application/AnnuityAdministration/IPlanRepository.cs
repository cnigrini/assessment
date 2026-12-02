using Annuities.Domain.AnnuityAdministration;

namespace Annuities.Application.AnnuityAdministration;

public interface IPlanRepository
{
    void Add(Plan plan);

    Task<Plan?> GetAsync(Guid planId);

    // The most recent plans first. With an adviser ID, only that adviser's.
    Task<List<Plan>> ListAsync(string? adviserId);
}
