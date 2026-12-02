namespace Annuities.Domain.Payments;

// The annuitant's bank account that income is paid into.
public sealed record BankAccount(string AccountHolder, string AccountNumber, string BranchCode);
