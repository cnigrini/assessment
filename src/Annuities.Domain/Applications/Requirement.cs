namespace Annuities.Domain.Applications;

// One item on the onboarding checklist, e.g. identity verification for one life insured.
public sealed class Requirement
{
    private Requirement()
    {
    }

    public Requirement(string type, string? personIdNumber)
    {
        Id = Guid.NewGuid();
        Type = type;
        PersonIdNumber = personIdNumber;
    }

    public Guid Id { get; private set; }

    public string Type { get; private set; } = "";

    // Set for requirements that apply to one person, e.g. identity verification.
    public string? PersonIdNumber { get; private set; }

    public DateOnly? CompletedOn { get; private set; }

    public bool IsCompleted => CompletedOn is not null;

    public void Complete(DateOnly completedOn)
    {
        CompletedOn = completedOn;
    }
}
