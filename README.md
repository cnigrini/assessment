# Life Annuities platform

A rules-driven platform for life annuities, built for the Life Annuities technical assessment. It supports the product in the brief, **Income with Capital Preservation (Plan 29)**, and is designed so that similar products can be added mostly through configuration.

The brief asks for a design of the platform and a meaningful part of it working. I built the core journey end to end:

**quote → application and requirements → plan activated → commission → monthly payment run with tax → payment sent to the bank → death notified and payments stopped**

The rest of the brief is covered in the designs, which say for each module what is built and what is design only.

---

## Run it

You need **Docker Desktop**. From the repository root:

```bash
docker compose up -d --build
```

The first build takes a few minutes. Then create some demo data, with the stack running:

```bash
docker compose --profile demo run --rm demo-data
```

The demo data is created through the API, so it passes the same rules as real use. It gives plans whose payments are Paid, Sent, OutcomeUnknown and Failed, a plan with a death notified, a plan without a bank account, applications still in progress, and a quote referred for a special quote.

| What | Address | Sign in |
|---|---|---|
| Frontend | http://localhost:8081 | Click `adviser1`, `adviser2` or `admin1` (each password is the user name) |
| API | http://localhost:8080 | `POST /auth/token` with a demo user |
| Grafana | http://localhost:3000 | `admin` / `admin`, then **Dashboards → Life Annuities overview** |
| pgAdmin | http://localhost:8082 | No sign-in; already connected to the database |
| RabbitMQ | http://localhost:15672 | `annuities` / `annuities` |

To start again with an empty database: `docker compose down -v` (this deletes all data).

## Try the journey

1. Sign in as **adviser1** and create a **New quote**. The quote shows every pricing step.
2. Fill in the lives' names and ID numbers and **Capture application**. The requirements checklist comes from the product's rules.
3. Sign in as **admin1**. On **Home**, open the application. Record the tax number, complete each requirement and record the date the funds cleared. The plan is activated by whichever step is last.
4. Open the plan. A moment later the Worker has worked out the adviser's commission and set up the income schedule.
5. Record the bank account (it must be in the annuitant's name), then go to **Payment run** and start the month shown. Back on the plan, the payment moves from Queued to Sent; **Bank: paid** confirms it.
6. **Notify a death** on a plan: nothing due after the date of death is paid.

The simulated bank answers by the account number's last four digits: `0000` is rejected, `9999` gives no answer (OutcomeUnknown), `8888` is unavailable, anything else is accepted.

## How it is built

- **A modular monolith** in .NET 10, with the modules from the brief: Quotation, Application, Annuity Administration, Payments, Remuneration, Servicing (and Claims, in the design). Two processes share one codebase: the **API** for requests, and the **Worker** for messages, the monthly payment run and sending payments to the bank.
- **The domain is at the centre.** `Annuities.Domain` holds the business rules and calculations and depends on nothing. `Application` holds the use cases, `Infrastructure` the database, messaging and rules engine, and the API and Worker are thin hosts.
- **Rules in configuration, calculations in code.** Yes/no rules (eligibility, required documents, special quotes) are JSON per product, run by Microsoft RulesEngine. Calculations are plain C# classes with the brief's figures as named constants. A product's `product.json` names the pricing and commission classes it uses, and its rates are effective-dated files. [Design 4](docs/04-rules-and-products.md) shows how a new product is added.
- **Reliable messaging.** Changes and the messages they raise are saved in one transaction (a transactional outbox). The Worker publishes them to RabbitMQ, and every consumer is safe to run twice: event consumers keep an inbox, and a payment is only sent while it is still Queued. A payment with no answer from the bank is recorded as OutcomeUnknown and never sent again automatically.
- **Explainable figures.** Every amount is rounded to the cent at each step, each quote keeps its full pricing and the rates it used, each payment keeps its tax calculation, and every change writes an audit entry in the same transaction.
- **Observability.** Logs, traces and metrics go through OpenTelemetry to Grafana. One trace follows a request through the outbox and RabbitMQ to every consumer.
- **Security.** JWT with role policies (Adviser, Administrator), and advisers only see their own records.

## Tests

```bash
dotnet test Annuities.slnx
```

173 tests: domain calculations and rules (including every worked example in the brief), use cases with in-memory fakes, the product files and rules as configured, and integration tests that run the real API and Worker against PostgreSQL and RabbitMQ in containers (Docker must be running). For the unit tests only:

```bash
dotnet test Annuities.slnx --filter "Category!=Integration"
```

GitHub Actions runs the unit tests and builds the frontend on every pull request, and the full suite on `main`.

## Assumptions

The brief leaves some rules open. Every gap I filled is listed and numbered in [docs/00-assumptions.md](docs/00-assumptions.md), and the code refers to them by number. The main ones:

- The brief gives no annuity rates, so pricing uses **fictional, effective-dated rates** that depend on age next birthday and single or joint lives. The sum assured is the net investment, and the CPLA is sized so that its income pays the CPLC premium exactly.
- **The quote comes first**: it is valid for 7 days, and funds that clear later are re-quoted at that date's rates.
- **The build handles compulsory money only.** Optional money, the exempt capital portion, tax directives, guarantee and continuation options, cooling-off, claims and lump-sum tax are designed but not built.
- External parties (identity and source-of-funds checks, the bank, the tax authority) are simulated at clear boundaries.

## Documents

| Document | What it covers |
|---|---|
| [Assumptions](docs/00-assumptions.md) | Every assumption, numbered |
| [Design 1: System overview](docs/01-system-overview.md) | Scope (built and design only), context and containers, messaging, security and audit, observability, the move to AWS |
| [Design 2: Code structure](docs/02-code-structure.md) | Projects and modules, dependency rules, the domain model, conventions, testing and CI |
| [Design 3: Data flow](docs/03-data-flow.md) | Each step of the journey as a sequence, and the state of each record |
| [Design 4: Rules and product configuration](docs/04-rules-and-products.md) | How products, rules and rates are configured, versioned and added |

## Technology

.NET 10, ASP.NET Core, EF Core 10 with PostgreSQL 17, RabbitMQ 4.1 (RabbitMQ.Client), Microsoft RulesEngine, OpenTelemetry with Grafana (Loki, Tempo, Prometheus), React 19 with Vite and TypeScript, xUnit, Shouldly and Testcontainers, Docker Compose and GitHub Actions.
