namespace Annuities.Domain.Common;

// A life insured. For compulsory money the first life is also the policy owner.
public sealed record Person(string FullName, string IdNumber, DateOnly DateOfBirth);
