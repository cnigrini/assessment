# Design 4: Rules and product configuration

The brief asks for a platform where products with "similar, but not identical" rules can be added later. This design explains how a product is defined, where each kind of rule lives, and what it takes to add a new product.

## 4.1 The principle

> **What varies between products is data. How a calculation works is code.**

Products differ in their eligibility limits, the covers they include and their rates. These are data. Products also differ in how they are priced and how commission is paid. That is behaviour, so it lives in a small C# class per product, which the product definition names.

Every rule therefore falls into one of three kinds:

| Kind | Examples | Where it lives | Why |
|---|---|---|---|
| **Eligibility and requirements**: yes/no decisions that vary by product | Entry ages, minimum purchase, special quote threshold, medical evidence above R5m, owner rules for compulsory money, claim document checklist | **Microsoft RulesEngine** JSON workflows, one set per product | Easy to read, change and compare between products. A failed rule maps directly to an error code. |
| **Calculations**: money, to the cent | Pricing, monthly tax, commission, DIF and Score | **C# classes**, with the brief's figures as named constants | Compile-time safety, explicit rounding at every step, and tests directly against the brief's worked examples. |
| **Date rules** | Inception date, payment and instruction dates | **C# classes** using the business calendar | Date logic is where subtle bugs hide, so it needs the strongest tests. |

Keeping calculations out of RulesEngine is deliberate. Expression strings can't express "round to the cent at every step" clearly, aren't checked by the compiler, and are hard to step through in a debugger. Pass/fail rules are the opposite: they gain from being declarative.

## 4.2 Where configuration lives

```text
products/
└── plan-29/
    ├── product.json                 Product definition: covers, lives, money types, pricing and commission classes
    ├── eligibility.rules.json       RulesEngine workflows: quote eligibility, onboarding requirements, claim requirements
    └── rates/
        ├── 2026-01-01.json          Effective-dated rate tables (CPLC premium, CPLA income, Income Annuity income)
        └── 2027-03-01.json          A rate change is a new file. Old files are never edited.

reference-data/
├── tax/2026-27.json                 Income tax bands and rebates (one file per tax year)
└── public-holidays.json             Public holiday dates used by the business calendar
```

Tax tables and public holidays are **reference data**, not product data. They come from legislation and apply to every product, so each is defined once and versioned by tax year or by date.

Configuration is checked into source control. Every change is reviewed through a pull request, versioned and auditable. A business-maintained configuration store with an approval workflow is the natural next step, and the same file formats would carry over unchanged.

## 4.3 The product definition

`products/plan-29/product.json`:

```json
{
  "code": "PLAN-29",
  "name": "Income with Capital Preservation",
  "version": 1,
  "effectiveFrom": "2026-01-01",
  "pricing": "CapitalPreservationPricing",
  "commission": "CapitalPreservationCommission"
}
```

The brief's figures (the 2% adviser fee cap; 11.5, 80, 12, 25, 3.2%, 80% and one third in the commission formula; 1.2% and 1.1% for DIF and Score) are **named constants in the class that applies them**. Each figure sits next to the rule that uses it, so a reader never has to jump between a JSON file and the code to follow a calculation.

One detail: the brief defines second-year commission as "one third" of the initial commission. It is calculated as `initial / 3`, not `initial × 0.3333`, because a truncated decimal fraction can round to a different cent.

## 4.4 Eligibility rules (RulesEngine)

`products/plan-29/eligibility.rules.json` has three workflows, one for each step of the journey. The rule name doubles as the error or requirement code the API returns.

```json
[
  {
    "WorkflowName": "quote-eligibility",
    "Rules": [
      {
        "RuleName": "AGE_OUT_OF_RANGE",
        "ErrorMessage": "Each life insured must be between 55 and 85 years old, based on age next birthday at inception.",
        "Expression": "input.YoungestAge >= 55 AND input.OldestAge <= 85"
      },
      {
        "RuleName": "BELOW_MINIMUM_PURCHASE",
        "ErrorMessage": "The minimum purchase amount is R250,000.",
        "Expression": "input.PurchaseAmount >= 250000"
      },
      {
        "RuleName": "SPECIAL_QUOTE_REQUIRED",
        "ErrorMessage": "Purchase amounts above R20,000,000 require a special quote.",
        "Expression": "input.PurchaseAmount <= 20000000"
      }
    ]
  },
  {
    "WorkflowName": "application-validation",
    "Rules": [
      {
        "RuleName": "OWNER_MUST_BE_FIRST_LIFE",
        "ErrorMessage": "For compulsory money the policy owner must be the first life insured.",
        "Expression": "input.OwnerIsFirstLife"
      }
    ]
  },
  {
    "WorkflowName": "onboarding-requirements",
    "Rules": [
      { "RuleName": "IDENTITY_VERIFICATION", "Expression": "true" },
      { "RuleName": "ADDRESS_VERIFICATION", "Expression": "true" },
      { "RuleName": "SOURCE_OF_FUNDS_VERIFICATION", "Expression": "true" },
      { "RuleName": "TAX_NUMBER", "Expression": "true" },
      { "RuleName": "MEDICAL_EVIDENCE", "Expression": "input.SumAssured > 5000000" },
      { "RuleName": "UNDERWRITING_DECISION", "Expression": "input.SumAssured > 5000000" }
    ]
  }
]
```

Two workflow styles share one engine:

- **Validation workflows** (`quote-eligibility`, `application-validation`): every rule must pass, and each failure is returned with its code and message. The one exception is `SPECIAL_QUOTE_REQUIRED` on its own: the quote is referred for a special quote rather than declined.
- **Requirement workflows** (`onboarding-requirements`): each rule that passes *adds* a requirement with that code to the checklist. A claim-requirements workflow follows the same pattern (design only).

The input to each workflow is a flat **facts** record that the application layer builds: `QuoteFacts`, `ApplicationFacts` or `RequirementFacts`, with ages already calculated. Expressions stay trivial, and the hard parts (age calculation, business days) stay in tested C#.

RulesEngine is only used through `IEligibilityEvaluator` in the application layer. The domain never sees it, so it could be swapped for another engine, or for plain C#, without touching business logic.

## 4.5 Calculation components

Interfaces are used **only where products genuinely differ**: pricing and commission. Everything else is a plain class or function, either configured with product parameters or shared by all products.

```mermaid
classDiagram
    direction LR
    class IPricingModel {
        <<interface>>
        Price(PricingInput, RateSet) PricingResult
    }
    class ICommissionCalculator {
        <<interface>>
        Calculate(monthlyPremium, youngestAge) CommissionResult
    }
    IPricingModel <|.. CapitalPreservationPricing
    ICommissionCalculator <|.. CapitalPreservationCommission

    class InceptionDateRule {
        InceptionDate(requirementsMetOn) DateOnly
    }
    class PaymentDateRule {
        For(year, month) PaymentDates
    }
    class IncomeTaxCalculator {
        <<static>>
        MonthlyTax(gross, age, TaxTables) IncomeTaxResult
    }

    class Product {
        ProductDefinition Definition
        IPricingModel Pricing
        ICommissionCalculator Commission
    }
    Product --> IPricingModel
    Product --> ICommissionCalculator
```

| Class | Module | Why it is shaped this way |
|---|---|---|
| `CapitalPreservationPricing` | Quotation | Implements `IPricingModel`, because pricing changes from product to product (see 4.8). |
| `CapitalPreservationCommission` | Remuneration | Implements `ICommissionCalculator`, because commission changes from product to product. |
| `InceptionDateRule` | Applications | A plain class. The brief's rule (last three business days) applies as written. |
| `PaymentDateRule`, `IncomeTaxCalculator`, `TaxTables` | Payments | Plain classes. Payment dates and tax come from the brief and legislation, not from a product. |

- At startup, the product catalogue reads each `product.json` and creates the named pricing and commission classes. That gives a `Product`: everything a use case needs to price and pay commission for that product.
- Use cases ask the catalogue for the `Product` behind a quote or plan. They never branch on a product code.
- Every calculation is a pure function of its inputs: no I/O, no clock. That makes it simple to test exhaustively.

## 4.6 Versioning and effective dates

| What changes | How it is handled |
|---|---|
| **Rates** | A new rate file with a later effective date. A quote uses the rates in force on its quote date. A re-quote after expiry uses the funds-cleared date (assumption Q2). |
| **Product rules** | A new product version (`"version": 2`, new effective date). New business uses the latest version. |
| **Existing policies** | Each plan stores the product version and rate set it was incepted on, and is always serviced on those terms. A rule change never alters an in-force policy by accident. |
| **Tax tables** | Reference data, replaced when a new tax year's table is published. |

## 4.7 Checking the configuration

Bad configuration must fail loudly, never surface as a wrong payment:

| Check | How |
|---|---|
| The pricing and commission classes named in `product.json` exist | The catalogue throws while loading, so the API and Worker refuse to start. |
| Rate tables cover every age from 55 to 85, for single and joint lives | A test runs against the real rate file. |
| Each rule gives the right answer at its limits (55/85, R250,000, R20m, R5m) | Tests run the real rules file through RulesEngine. |
| A rule that cannot run, e.g. a mistyped property | RulesEngine is set to throw (`EnableExceptionAsErrorMessage = false`), so it is never mistaken for a failed rule. |
| Tax bands join up | At every threshold, the tax equals the next band's base amount (e.g. 18% × R250,000 = R45,000). Covered by tests. |

## 4.8 Adding a new product

Example: **Plan 31, Guaranteed Life Income**. It's an Income Annuity on its own, without capital preservation, with an entry age of 60 to 90 and no life cover commission.

| Step | Change | Code change? |
|---|---|---|
| 1 | Create `products/plan-31/product.json`. | No |
| 2 | Copy and adjust `eligibility.rules.json`, e.g. ages 60 to 90. | No |
| 3 | Add its rate tables. | No |
| 4 | Name `IncomeOnlyPricing` as the pricing model. It's new: the Income Annuity receives the full net investment. | **Yes**: one small class implementing `IPricingModel`, plus one line in the catalogue that creates it |
| 5 | Set `"commission": "NoCommission"`. | **Yes**: a trivial `NoCommission` class and one line in the catalogue, reused by any product without commission |
| 6 | Add tests for the new pricing component and the product's acceptance examples. | Tests only |

Tax, payment dates, inception, cooling-off, the payment run, death notifications and messaging are all **reused unchanged**. The only new code is the part that is genuinely new to the business.
