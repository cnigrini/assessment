# Design 2: Code structure

The codebase is a **modular monolith with clean architecture layering**. Layers keep business rules free of infrastructure. Modules follow the business journey (apply, quote, activate, pay, service), so one can later be extracted into its own service if independent releases, scaling or isolation justify it.

## 2.1 Modules

| Module | Responsible for | Built |
|---|---|---|
| **Quotation** | Quote, eligibility, pricing, validity, re-quote | Yes |
| **Application** | Application capture and validation, requirements checklist, funds cleared, inception date, activation | Yes |
| **Annuity administration** | The plan: three covers, lives, beneficiaries, plan status | Yes |
| **Servicing** | Changes to an in-force plan: death notifications, bank-detail changes, proof of life | Death notification only |
| **Payments** | Payment schedule, monthly payment run, payment instructions, dispatch and outcomes | Yes, except failure handling and reconciliation |
| **Remuneration** | Commission, DIF and Score | Yes, except reversal and clawback |
| **Claims** | Claim requirements, decisions and payouts | Design only |

In code the Application module's folder and namespace are `Applications` (plural), so they don't clash with the `Annuities.Application` layer project.

Quotation and Application are separate because they change for different reasons. Pricing rules are owned with Actuarial. Onboarding requirements are owned with Operations and Risk.

## 2.2 Repository layout

```text
/
├── src/
│   ├── Annuities.Domain/                Pure business model and rules. No framework dependencies.
│   │   ├── Common/                      Money.Round, AgeCalculator, BusinessCalendar, BusinessRuleException
│   │   ├── Products/                    Product (code, version, and the pricing and commission classes it uses)
│   │   ├── Quotation/                   Quote aggregate, rates, IPricingModel, CapitalPreservationPricing
│   │   ├── Applications/                AnnuityApplication aggregate, Requirement, InceptionDateRule
│   │   ├── AnnuityAdministration/       Plan aggregate (three covers, lives insured)
│   │   ├── Servicing/                   DeathNotification
│   │   ├── Payments/                    IncomeSchedule, PaymentInstruction, PaymentRun, BankAccount, PaymentDateRule, income tax
│   │   └── Remuneration/                PlanRemuneration, ICommissionCalculator, CapitalPreservationCommission, DIF and Score
│   │
│   ├── Annuities.Application/           Use cases (command and query handlers) and ports, one folder per module
│   │   ├── Abstractions/                IUnitOfWork, IAuditLog, IOutbox, IInbox, IProductCatalogue, IEligibilityEvaluator,
│   │   │                                ICurrentUser (each module's own ports, such as IPaymentGateway, live in its folder)
│   │   ├── Messages/                    Work messages and business events exchanged between modules
│   │   └── BusinessMetrics.cs           Business counters (quotes, payment runs, payment statuses), recorded after each save
│   │
│   ├── Annuities.Infrastructure/        Adapters for the ports
│   │   ├── Persistence/                 AnnuitiesDbContext, EF configurations, migrations, outbox, inbox, audit
│   │   ├── Messaging/                   RabbitMQ topology (exchanges, queues, dead-lettering) and message JSON settings
│   │   ├── Telemetry/                   OpenTelemetry setup, our trace spans for messages, outbox metrics
│   │   ├── Rules/                       Microsoft RulesEngine adapter (implements IEligibilityEvaluator)
│   │   ├── Products/                    Loads product definitions and rates from /products
│   │   ├── ReferenceData/               Loads the tax table and public holidays from /reference-data
│   │   └── External/                    Simulated bank (the payment capability)
│   │
│   ├── Annuities.Api/                   ASP.NET Core host: endpoints per module, JWT, OpenTelemetry
│   └── Annuities.Worker/                Generic host: outbox relay, queue consumers (one per queue), payment run scheduler, payment dispatcher
│
├── products/                            Product definitions as versioned JSON (see Design 4)
├── reference-data/                      Tax table and rebates (appendix A5), public holidays
│
├── tests/
│   ├── Annuities.Domain.Tests/          Calculations and rules, including every worked example in the brief
│   ├── Annuities.Application.Tests/     Use-case behaviour with in-memory fakes
│   ├── Annuities.Infrastructure.Tests/  Product catalogue and eligibility rules, run against the real files in /products
│   └── Annuities.IntegrationTests/      The real API and Worker against PostgreSQL and RabbitMQ in Testcontainers
│
├── web/                                 React + Vite (TypeScript) scratch frontend: one screen per step of the journey, no business logic
├── docs/                                Design documents and assumptions
├── tools/                               Demo data (created through the API) and the Grafana dashboard
├── .github/workflows/ci.yml             Build and test on every pull request and on main
├── docker-compose.yml
├── global.json                          Pins the .NET 10 SDK
├── dotnet-tools.json                    Local tools (dotnet-ef for migrations)
├── Directory.Build.props                Shared settings: net10.0, nullable, warnings as errors
└── Directory.Packages.props             Central package version management
```

## 2.3 Dependency rules

```mermaid
flowchart TB
    api["Annuities.Api"]
    worker["Annuities.Worker"]
    infra["Annuities.Infrastructure"]
    app["Annuities.Application"]
    domain["Annuities.Domain"]

    api --> app
    api --> infra
    worker --> app
    worker --> infra
    infra --> app
    app --> domain

    classDef core fill:#e8f1fb,stroke:#2b6cb0,color:#1a365d
    classDef edge fill:#f7f7f7,stroke:#888,color:#222
    class domain,app core
    class api,worker,infra edge
```

Dependencies point **inward only**, and the project references enforce it. `Domain` cannot reach EF Core or RabbitMQ because it doesn't reference them.

1. `Domain` references nothing except the .NET base library. No EF Core, no RabbitMQ, no RulesEngine.
2. `Application` references `Domain` only. It talks to the outside world through interfaces it owns.
3. `Infrastructure` implements those interfaces. It is the only project that references EF Core, Npgsql, `RabbitMQ.Client` or `RulesEngine`.
4. `Api` and `Worker` are composition roots. They wire up dependencies and contain no business logic.
5. **Modules don't reach into each other's internals.** A module may use `Common` and its own folder. Each rule lives in the module that owns it: pricing in Quotation, the inception date in Applications, payment dates and tax in Payments, commission in Remuneration. It talks to another module in one of two ways:
   - **In the same transaction**, through an application service. For example, `PlanActivation` creates the plan and completes the application together, so one never exists without the other.
   - **Asynchronously**, through messages (`Application/Messages`), when the reaction can happen later and independently. For example, Payments builds the schedule from `policy.incepted`.

## 2.4 Core domain model

```mermaid
classDiagram
    direction LR

    class Quote {
        Guid Id
        string ProductCode
        int ProductVersion
        string AdviserId
        DateOnly QuoteDate
        DateOnly ExpiryDate
        decimal PurchaseAmount
        List~DateOnly~ LivesDatesOfBirth
        DateOnly RatesEffectiveFrom
        PricingResult Pricing
        QuoteStatus Status
        CreatePriced()
        CreateReferredForSpecialQuote()
    }

    class AnnuityApplication {
        Guid Id
        Guid QuoteId
        Guid NewQuoteId
        string AdviserId
        string FirstLifeIdNumber
        string TaxNumber
        DateOnly FundsClearedOn
        ApplicationStatus Status
        Guid PlanId
        Capture()
        CompleteRequirement()
        RecordFundsCleared()
        RecordTaxNumber()
        RequireNewQuote()
        AcceptNewQuote()
        RequirementsMetOn
    }

    class Requirement {
        Guid Id
        string Type
        string PersonIdNumber
        DateOnly CompletedOn
    }

    class Plan {
        Guid Id
        Guid ApplicationId
        Guid QuoteId
        string AdviserId
        string FirstLifeIdNumber
        string TaxNumber
        decimal SumAssured
        DateOnly ScheduleIssuedOn
        DateOnly InceptionDate
        PlanStatus Status
        Activate()
    }

    class Cover {
        CoverType Type
        string PolicyNumber
        decimal MonthlyAmount
    }

    class Person {
        string FullName
        string IdNumber
        DateOnly DateOfBirth
    }

    class IncomeSchedule {
        Guid PlanId
        string AnnuitantName
        decimal GrossMonthlyIncome
        DateOnly FirstPaymentMonth
        DateOnly AnnuitantDateOfBirth
        BankAccount BankAccount
        RecordBankAccount()
    }

    class PaymentInstruction {
        string PaymentReference
        Guid PlanId
        DateOnly DueMonth
        DateOnly PaymentDate
        BankAccount BankAccount
        decimal GrossIncome
        int AgeOnPaymentDate
        IncomeTaxResult Tax
        PaymentStatus Status
        Create()$
        MarkSent()
        MarkOutcomeUnknown()
        MarkPaid()
    }

    class PaymentRun {
        DateOnly DueMonth
        int InstructionCount
        decimal TotalGross
        decimal TotalTax
        decimal TotalNet
    }

    class PlanRemuneration {
        Guid PlanId
        string AdviserId
        DateOnly InceptionDate
        CommissionResult Commission
        NewBusinessProduction Production
        DateOnly SecondYearCommissionDueOn
        Calculate()$
    }

    class DeathNotification {
        Guid PlanId
        string PersonIdNumber
        DateOnly DateOfDeath
        DateOnly NotifiedOn
        string ReportedBy
        string Channel
        Record()$
    }

    class AuditEntry {
        DateTimeOffset OccurredAt
        string Actor
        string Action
        string RecordType
        string RecordId
        json Details
    }

    AnnuityApplication "1" *-- "*" Requirement
    AnnuityApplication "1" *-- "1..2" Person : lives insured
    AnnuityApplication ..> Quote : accepted quote
    Plan ..> AnnuityApplication : activated from
    Plan "1" *-- "3" Cover : Income Annuity, CPLA, CPLC
    Plan "1" *-- "1..2" Person : lives insured
    IncomeSchedule ..> Plan : by id only
    PaymentInstruction ..> IncomeSchedule : created from
    DeathNotification ..> Plan : by id only
    PlanRemuneration ..> Plan : by id only
```

- **Quote** stores the full pricing breakdown and the product version and rate set it used, so it can always be explained and reproduced.
- **AnnuityApplication** owns onboarding: the lives insured, the requirements checklist, cleared funds and, when needed, the new quote to accept. Identity, address and source-of-funds checks are one requirement per life. When everything is met, the plan is activated. (The class is not called `Application`, because that would clash with the `Annuities.Application` namespace in C#.)
- **Plan** is the aggregate root for the three related policies. They start on the same date and share lives, so they form one consistency boundary. Each **Cover** has its own policy number and monthly amount: the client's income for the Income Annuity, and the life cover premium for the CPLA and CPLC.
- **PaymentInstruction** and **PlanRemuneration** belong to other modules and refer to a plan *by ID only*. A payment run can then process thousands of payments without loading or locking plans. Each instruction carries a durable **payment reference**, created before dispatch and used for reconciliation.
- **AuditEntry** is written with every business change (Design 1.4). It is append-only.
- **Amounts are plain `decimal`s.** Every calculation step that produces an amount goes through `Money.Round` (half away from zero, assumption G1). The tests check each calculation to the cent against the brief.

## 2.5 Key conventions

| Topic | Convention |
|---|---|
| Use cases | One handler class per command or query, called directly from the endpoint. No mediator library, which keeps the call path explicit and easy to debug. |
| Transactions | One command, one transaction: the business change, its audit entry and its outbox messages are committed together. |
| Validation | Request shape is validated at the API edge. Business rules are checked in the domain or the eligibility rules, and every violation is returned together as a `Problem Details` response. |
| Errors | A broken business rule throws a `BusinessRuleException` with a stable code, e.g. `ADVISER_FEE_TOO_HIGH`. One exception handler in the API turns it into a 422 `Problem Details` response with that code. |
| Time | All code gets "today" from `TimeProvider`, so every date rule can be tested for any date. |
| Current user | Handlers receive the user from `ICurrentUser` (populated from the JWT), for record-level checks and the audit trail. |
| Persistence | EF Core with explicit configurations, migrations checked into source control, and optimistic concurrency on aggregates. |
| Money in the database | `numeric(18,2)`. Never `float` or `double`. |
| Packages | Central package management. Libraries are chosen for licence clarity: `RabbitMQ.Client`, `RulesEngine` (MIT), xUnit, Shouldly, Testcontainers. |

## 2.6 Testing strategy

| Level | Scope | Examples |
|---|---|---|
| Domain unit tests | Pure calculations and rules: fast, no I/O. The largest suite. | Monthly tax of R3,925 on R30,000 at age 66. Commission of R24,548.16 and R8,182.72. Tax band boundaries. Inception in the last three business days. A payment date moved back from a Sunday or a holiday. |
| Infrastructure tests | The product catalogue and RulesEngine, run against the real files in `/products`. | Plan 29 loads with its pricing and commission classes. Rates cover ages 55 to 85 for single and joint lives. Each rule at its limits: 55/85, R250,000, R20m, R5m. |
| Application tests | Use-case orchestration with in-memory fakes. | Re-quote when funds clear after expiry. A death notification stops future payments. An adviser cannot read another adviser's quote. |
| Integration tests | The real API, PostgreSQL and RabbitMQ in Testcontainers. | The outbox delivers `policy.incepted` **at least once** and the consumer applies it exactly once (inbox). A redelivered dispatch message does not resubmit a payment. A timeout leaves the instruction `OutcomeUnknown`. JWT role policies hold. |
The worked examples in the brief are used as **acceptance tests**, named after them so a reviewer can find them immediately.

## 2.7 Continuous integration

GitHub Actions runs `.github/workflows/ci.yml`:

| Trigger | What runs | Purpose |
|---|---|---|
| Pull request | Restore, build (warnings as errors), unit and application tests. A second job type-checks and builds the React frontend. | Fast required checks before merge, targeting a few minutes |
| Push to `main` | Everything above, plus integration tests against real PostgreSQL and RabbitMQ (Testcontainers) | A verified build of `main` |

In the target environment, the `main` build would also build and scan the container images, push them to ECR, and hand the same versioned image to Octopus to promote through DEV, QA, UAT and PROD, with Terraform managing infrastructure. Those steps need an AWS account, so they are left out of the assessment.
