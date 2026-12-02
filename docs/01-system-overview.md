# Design 1: System overview

This design shows the platform in its environment and how it is split into running containers. The diagrams follow the C4 model: a **system context** view, then a **container** view. Section 1.7 maps the local setup onto AWS.

## 1.0 Scope: built vs designed

The brief asks for the platform to be designed and a meaningful part of it built. The designs cover the whole platform. The code implements one end-to-end slice, from **quote through to monthly income payments**, across every layer: API, rules, database, messaging, worker and telemetry.

| Module / area | Built | Design only |
|---|---|---|
| Products and rules | Plan 29 as versioned configuration naming its pricing and commission classes. Eligibility and requirement rules in RulesEngine. Products and rates are loaded at startup, which fails straight away on a bad file or an unknown pricing or commission class. | A business-facing configuration store with an approval workflow. |
| Quotation | Eligibility, pricing, 7-day validity, referral above R20m. | The special-quote process itself. |
| Application | Application capture and validation, requirements checklist (including medical evidence above R5m), funds cleared, re-quote when funds clear after expiry, inception date, activation of the plan. | Underwriting process. Real identity-verification integration (simulated). |
| Annuity administration | Plan with its three covers, lives and status. | Cooling-off cancellation and refund. |
| Income tax | Monthly tax on compulsory money using the tax table and age rebates, as in the brief's example. | Optional money (exempt capital portion), tax directives and voluntary rates, lump-sum tax, tax remittance by the 7th, annual tax certificates. |
| Money type | Compulsory money. | Optional money. |
| Payments | Income schedule built from `policy.incepted`. Bank account capture. Monthly payment run with tax, net, payment and instruction dates, idempotent per month, started by the Worker on the instruction date. Dispatch through a work queue with capped concurrency. Honest payment status, including `OutcomeUnknown` on a timeout and `Paid` only once the bank confirms. Simulated bank. | Reconciliation of unknown outcomes against the bank, bank-detail verification and the 5-day cut-off, retrying failed payments in the next run, suspension after three failures, catch-up payments, proof of life, controlled resume after an outage. |
| Servicing | Death notification (who reported it and the channel). `life.death-notified` stops every payment due after the date of death: later runs skip the plan and queued payments are stopped. | Bank-detail changes, proof of life, overpayment recovery. |
| Remuneration | Initial and second-year commission, DIF and Score, built from `policy.incepted`. | Cooling-off commission reversal, 50% clawback on death within 24 months. |
| Claims | | Claim documents, decision deadline, payouts, resuming a joint-life survivor's income, estate reporting. |
| Messaging | Transactional outbox, inbox for idempotent consumers, dead-lettering. Work queue `payments.dispatch`. Business events `policy.incepted` (consumed by Payments and Remuneration) and `life.death-notified` (consumed by Payments). | `policy.cancelled`, and the Claims and Remuneration consumers of `life.death-notified`. |
| Platform | JWT with role policies and record-level access, business audit trail, OpenTelemetry to Grafana, Docker Compose, GitHub Actions CI, React scratch frontend. | Entra ID, AWS deployment (Terraform, ECR, Octopus). |

## 1.1 System context

Who uses the platform, and which external systems it talks to.

```mermaid
flowchart TB
    adviser(["Financial adviser<br/>Quotes and applications"])
    ops(["Operations administrator<br/>Onboarding and servicing"])
    claims(["Claims assessor<br/>Assesses and decides claims"])
    finance(["Finance user<br/>Payment runs and reconciliation"])

    platform["<b>Life Annuities Platform</b><br/>Quotation, application, annuity administration,<br/>servicing, income payments, tax, remuneration"]

    entra["Enterprise identity<br/>Entra ID"]
    bank["Payment capability<br/>Instructions, outcomes,<br/>account verification"]
    kyc["Identity verification service<br/>Identity, address, source of funds"]
    sars["Tax authority<br/>Directives, tax remittance, certificates"]
    funds["Retirement funds<br/>Compulsory money in, refunds out"]
    estate["Estate reporting service"]

    adviser --> platform
    ops --> platform
    claims --> platform
    finance --> platform

    platform -- "validates tokens" --> entra
    platform <--> bank
    platform <--> kyc
    platform <--> sars
    platform <--> funds
    platform --> estate
```

For the assessment, every external system is simulated (assumption G5). Each one sits behind an interface in the code, so a real integration (REST or SOAP) replaces an adapter without touching business logic.

## 1.2 Containers

The platform runs as a **modular monolith** in two .NET processes that share one codebase and one database. The **API** handles synchronous requests. The **Worker** handles everything asynchronous: relaying the outbox, the monthly payment run, dispatching payment instructions, and consuming business events. Payment dispatch runs outside the API so that a payment outage, or its retries, cannot affect client-facing work such as capturing applications.

```mermaid
flowchart LR
    user(["Users<br/>(browser)"])

    subgraph platform["Life Annuities Platform (docker compose)"]
        direction LR
        web["<b>Web</b><br/>React + Vite (TypeScript)<br/>served by nginx"]
        api["<b>API</b><br/>ASP.NET Core (.NET 10)<br/>REST, JWT, commands and queries"]
        worker["<b>Worker</b><br/>.NET 10 hosted services<br/>payment run, payment dispatch,<br/>outbox relay, event consumers"]
        db[("<b>PostgreSQL</b><br/>business state, audit,<br/>outbox / inbox")]
        mq{{"<b>RabbitMQ</b><br/>work queue: payments.dispatch<br/>events: annuities.events"}}
        otel["<b>Grafana LGTM</b><br/>OpenTelemetry collector,<br/>Loki, Tempo, Prometheus"]
    end

    bank["Payment capability<br/>(simulated)"]

    user -- "HTTPS" --> web
    web -- "REST + JWT bearer" --> api
    api -- "EF Core / Npgsql" --> db
    worker -- "EF Core / Npgsql" --> db
    worker -- "publish (AMQP)" --> mq
    mq -- "consume (AMQP)" --> worker
    worker -- "instructions by payment reference" --> bank
    api -. "OTLP logs, traces, metrics" .-> otel
    worker -. "OTLP logs, traces, metrics" .-> otel
```

### How the containers interact

| From | To | Protocol | Purpose |
|---|---|---|---|
| Web | API | HTTPS / REST, JWT bearer | All user actions, through nginx at `/api`, so the browser talks to one address and no CORS set-up is needed. The frontend contains no business logic: it shows each role only the actions it may take, and the API checks the role again on every request. |
| API | PostgreSQL | Npgsql (EF Core) | Writes the business change, its audit entry **and** its outbox message in one transaction. |
| Worker | PostgreSQL | Npgsql (EF Core) | Reads the outbox, records processed messages in the inbox, runs payment runs, records payment outcomes. |
| Worker | RabbitMQ | AMQP 0-9-1 (`RabbitMQ.Client`) | Publishes outbox messages to the work queue and the event exchange. |
| RabbitMQ | Worker | AMQP 0-9-1 | Delivers dispatch work and business events. |
| Worker | Payment capability | Adapter (simulated) | Submits payment instructions with a durable payment reference. |
| API, Worker | Grafana LGTM | OTLP (gRPC) | Structured logs, distributed traces and metrics. |

### Why the API never publishes to RabbitMQ directly

The API writes each message to an **outbox table** in the same database transaction as the business change. The Worker's outbox relay then publishes it. Without this, a crash between the commit and the publish would lose the message, or a failed commit could publish something that never happened.

The relay can crash *after* publishing but *before* marking the message as sent. Delivery is therefore **at least once**, never exactly once. Each consumer records processed message IDs in an **inbox table**, in the same transaction as its own change, so a duplicate is recognised and has no effect. The queue is never the source of truth: PostgreSQL is.

## 1.3 Messaging topology

There are two messaging patterns, and they are kept separate:

- **Work queue (`payments.dispatch`):** one message per payment instruction, consumed by exactly one dispatcher. This is durable work, not news.
- **Business events (`annuities.events` topic exchange):** a fact that other modules may react to. Each consuming module has its own queue and subscribes only to the routing keys it needs.

```mermaid
flowchart LR
    relay["Outbox relay<br/>(Worker)"] --> work[["payments.dispatch<br/>work queue"]]
    relay --> ex{{"annuities.events<br/>topic exchange"}}

    work --> disp["Payment dispatcher"]

    ex -- "policy.incepted" --> q1["remuneration.policy-events"]
    ex -- "policy.incepted" --> q2["payments.policy-events"]
    ex -- "life.death-notified" --> q2
    ex -. "life.death-notified (design only)" .-> q1
    ex -. "life.death-notified (design only)" .-> q3["claims.policy-events"]
    ex -. "policy.cancelled (design only)" .-> q1
    ex -. "policy.cancelled (design only)" .-> q2

    work -. "after limited retries" .-> dlx{{"annuities.dead-letter"}}
    q1 -.-> dlx
    q2 -.-> dlx
```

- **Message format:** a JSON body, with `messageId` and `type` as AMQP message properties. The routing key is the type, for example `policy.incepted`. The W3C `traceparent` header is added with telemetry, so one trace runs from the HTTP request, through RabbitMQ, to the consumer.
- **Publishing:** the relay uses publisher confirms, so a message is marked as published only once RabbitMQ has stored it.
- **Acknowledgement:** a message is acknowledged only after its outcome is committed to PostgreSQL.
- **Failure handling:** consumer queues are quorum queues with a delivery limit of 5. A message that fails goes back on the queue; after five deliveries RabbitMQ moves it to the `annuities.dead-letter` queue, to be investigated and replayed. A poison message never blocks the queue, and retries are capped so an outage does not turn into a retry storm.
- **Concurrency:** the dispatcher's prefetch limit caps how many instructions are in flight with the payment capability at once.

## 1.4 Security and audit

- **Authentication.** In production, staff sign in with **Entra ID** (workforce), and **Entra External ID** is the option for customer identity. The API only validates tokens. For the assessment, the API issues its own JWTs from `POST /auth/token`, using seeded demo users and a symmetric key. Switching to Entra is a configuration change (authority and audience), not a code change.
- **Operation-level authorisation:** role-based policies on each endpoint.

| Role | Can do |
|---|---|
| Adviser | Create quotes, capture applications, view **their own** quotes, applications and plans |
| Administrator | Record requirements and funds, servicing (death notifications, bank details), view all |
| ClaimsAssessor | View and decide claims |
| Finance | Trigger and view payment runs, view payment status and outcomes |

- **Record-level authorisation.** Every quote, application and plan records the adviser who created it. Adviser queries are filtered to that adviser. A request for another adviser's record returns 404, so the existence of other records isn't revealed.
- **Business audit trail.** Each business change writes an `audit_entries` row in the **same transaction** as the change. The row records who (the signed-in user, or `system` for the Worker), what (the action and the record), when, and the decision inputs as JSON, such as the product version and rate set behind a quote. Rows are only ever added, never changed, and the table is separate from the technical logs. Personal details such as tax numbers and bank accounts are deliberately left out of it. This is how every financial change can be explained after the fact.
- **Personal data:** ID numbers and bank account numbers are masked in logs and traces.

## 1.5 Observability

All telemetry is emitted with **OpenTelemetry**, which is vendor-neutral. Locally it goes to Grafana. In AWS the same instrumentation exports to CloudWatch (section 1.7).

| Signal | What we capture |
|---|---|
| Logs | Structured `ILogger` logs, each with the trace ID of the request or message it belongs to, so a log line in Loki opens its trace in Tempo. |
| Traces | ASP.NET Core requests, database calls (Npgsql), and our own `publish` and `process` spans for RabbitMQ. The outbox saves the W3C `traceparent` of the request that raised each message, and the message carries it, so one trace runs from the HTTP request, through the outbox and RabbitMQ, to every consumer. |
| Metrics | Runtime and HTTP metrics, plus business metrics: `annuities.quotes.created` (by product and status), `annuities.messages.published` (by type, so `policy.incepted` counts new plans), `annuities.payment_run.net_amount` (ZAR), `annuities.payments` (by status) and `annuities.outbox.pending`. |

A Grafana dashboard, **Life Annuities overview**, is loaded automatically from `tools/grafana/annuities-overview.json`: business totals, payments by status, the outbox, API traffic and errors, warning and error logs, and recent traces.

Each process reports under its own service name, `annuities-api` or `annuities-worker`. Telemetry is only exported where `OTEL_EXPORTER_OTLP_ENDPOINT` is set, as it is in Docker Compose; the tests export nothing.

The key operational alerts:
- `annuities.outbox.pending` growing: messages are not getting through.
- `annuities.payments` with status `OutcomeUnknown` increasing: those payments need reconciliation before the payment deadline.

## 1.6 Running locally

A single `docker compose up` starts the six platform containers, `web`, `api`, `worker`, `postgres`, `rabbitmq` and `grafana` (the `grafana/otel-lgtm` image, on http://localhost:3000), plus `pgadmin` as a local tool for querying the database. The API applies EF Core migrations on startup. Product definitions and rates are JSON files in `/products`, and the demo users are in the API's configuration, so a reviewer gets a working system with one command.

| Address | What it is |
|---|---|
| http://localhost:8081 | The React frontend. Sign in as `adviser1`, `adviser2` or `admin1` |
| http://localhost:8080 | The API |
| http://localhost:3000 | Grafana: logs, traces and metrics. Sign in as `admin` / `admin` (it offers to change the password; you can skip) |
| http://localhost:15672 | RabbitMQ management (user `annuities`) |
| http://localhost:8082 | pgAdmin, already connected to the Annuities database (no login). Its first start takes about a minute |

The database starts empty. With the stack running (`docker compose up -d`), `docker compose --profile demo run --rm demo-data` creates demo records through the API, so they pass the same rules, audit trail and Worker as real use: plans with a payment that is Paid, Sent, OutcomeUnknown and Failed, a plan with a death notified, a plan without a bank account, an application awaiting requirements, an application needing a re-quote, and a quote referred for a special quote. It runs one monthly payment run and prints the IDs to open in the frontend. Each run adds a new set.

## 1.7 Running on AWS

The assessment runs locally in Docker, but every piece maps to the AWS target. Each AWS service sits behind the same port in the code, so moving is a matter of adapters and configuration.

| Local (assessment) | AWS target | What changes in the code |
|---|---|---|
| `web` (nginx) | React portal using the Sanlam UI library, behind the load balancer | Nothing (static build) |
| `api` container | ECS Fargate across availability zones, behind a load balancer | Nothing |
| `worker` container | ECS Fargate payment worker, scaled within the payment provider's limits | Nothing |
| PostgreSQL | RDS PostgreSQL Multi-AZ | Connection string |
| RabbitMQ work queue `payments.dispatch` | Amazon SQS (with a dead-letter queue) | A new adapter behind the queue port |
| RabbitMQ topic exchange `annuities.events` | Amazon EventBridge, once there are subscribers outside the core | A new adapter behind the event port |
| Self-issued JWT | Entra ID (workforce) / Entra External ID | Configuration: authority and audience |
| OpenTelemetry → Grafana LGTM | OpenTelemetry → CloudWatch (alarms to on-call) | Exporter configuration |
| Configuration and secrets in `appsettings` | AWS Secrets Manager / Parameter Store, IAM for workload permissions | Configuration provider |
| `docker compose` | Terraform for infrastructure, Octopus for promoting the same image from DEV to PROD | Not part of the app |

**Why RabbitMQ locally?** It gives both patterns (a work queue and publish/subscribe) in one container that runs anywhere. The application code depends on two small ports, a queue and an event publisher, so the AWS move is an adapter change. If keeping RabbitMQ in AWS were preferred, Amazon MQ for RabbitMQ is a drop-in alternative.
