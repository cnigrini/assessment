namespace Annuities.Application.Quotation;

// The facts the quote-eligibility rules are evaluated against. Ages are age next birthday at inception:
// the expected inception date when quoting, and the actual inception date when the plan is activated.
public sealed record QuoteFacts(int YoungestAge, int OldestAge, decimal PurchaseAmount);
