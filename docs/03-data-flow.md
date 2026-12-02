# Design 3: Data flow

This design follows a plan through its life: quote, application and activation, the monthly payment run, payment dispatch, and a death notification. It also shows the lifecycle states that control each step, and the status users can see. Steps marked *(design only)* are not part of the build (see the scope table in Design 1).

## 3.1 End-to-end overview

```mermaid
flowchart LR
    A["<b>Quote & accept</b><br/>Quotation"] --> B["<b>Apply & validate</b><br/>Application:<br/>requirements, funds"]
    B --> C["<b>Activate annuity</b><br/>Plan created, schedule issued,<br/>inception date fixed"]
    C --> D(["policy.incepted"])
    D --> E["<b>Establish payments</b><br/>Payments: schedule"]
    D --> F["Remuneration:<br/>commission, DIF and Score"]
    E --> G["Monthly payment run<br/>tax, net, instructions"]
    G --> H["Dispatch via work queue<br/>Queued → Sent → Paid"]
    C --> I["<b>Service & view status</b><br/>Servicing: death notification"]
    I --> J(["life.death-notified<br/>stop payments"])
```

The PDF's rules put the quote before the application: a quote is valid for seven days, and funds that clear after expiry trigger a re-quote (assumption Q0).

## 3.2 Quote

```mermaid
sequenceDiagram
    autonumber
    actor Adviser
    participant API as API (Quotation)
    participant Cat as Product catalogue
    participant Elig as Eligibility rules (RulesEngine)
    participant Price as Pricing model (C#)
    participant DB as PostgreSQL

    Adviser->>API: POST /quotes (product, lives, money type, amount, options)
    API->>API: Ages next birthday at the expected inception date
    API->>Cat: Get product + rates in force on the quote date
    API->>Elig: Evaluate quote eligibility workflow
    Elig-->>API: Pass, or every failed rule (e.g. AGE_OUT_OF_RANGE)
    alt Not eligible
        API-->>Adviser: 422 Problem Details with every failed rule
    else Purchase amount above R20m
        API->>DB: Save quote (ReferredForSpecialQuote) + audit entry
        API-->>Adviser: 201 Quote referred (no automatic terms)
    else Eligible
        API->>Price: Price (adviser fee → sum assured → CPLC premium → CPLA → income)
        Price-->>API: PricingResult (each step rounded to the cent)
        API->>DB: Save quote (Valid, expires quote date + 7 days) + audit entry
        API-->>Adviser: 201 Quote with income, premium, sum assured, requirements
    end
```

The quote stores every intermediate amount, the product version and the rate set used. Even after rates change, the figures can be explained and reproduced.

## 3.3 Application to activation

```mermaid
sequenceDiagram
    autonumber
    actor Adviser
    actor Ops as Administrator
    participant API
    participant App as AnnuityApplication
    participant Act as PlanActivation
    participant DB as PostgreSQL

    Adviser->>API: POST /applications (quoteId, ownerIdNumber, lives)
    API->>API: Rules: owner must be the first life (compulsory money)
    API->>API: Accept the quote (must still be valid)
    API->>App: Capture, with requirements from the product's rules
    App-->>App: Identity, address, source of funds per life, tax number, medical if SA > R5m
    API->>DB: Save application (AwaitingRequirements) + audit entry

    loop Each requirement
        Ops->>API: POST /applications/{id}/requirements/{requirementId}/complete<br/>(the tax number: POST /applications/{id}/tax-number with the number)
        API->>App: CompleteRequirement(requirementId, today), or RecordTaxNumber
        API->>Act: Activate if ready
        API->>DB: Save + audit entry
    end

    Ops->>API: POST /applications/{id}/funds-cleared (clearedOn)
    API->>App: RecordFundsCleared(clearedOn)
    alt Funds cleared after quote expiry
        API->>DB: Save new quote at the rates on the funds-cleared date
        App-->>App: RequoteRequired, with an "accept new quote" requirement
        API-->>Ops: 200 Application status RequoteRequired
        Adviser->>API: POST /applications/{id}/accept-new-quote
    end
    Act->>Act: All requirements met on date D: inception date from the rule
    Act->>Act: Quote-eligibility rules again, with ages at the actual inception date<br/>(if they fail: 422 with the failed rule, nothing saved)
    API->>DB: One transaction: application (Completed) + plan (InForce)<br/>+ audit entries + outbox policy.incepted
```

`PlanActivation` runs after every step that could be the last one: a requirement, cleared funds or an accepted new quote. It creates the plan and completes the application **in the same transaction**, so an application is never completed without its plan, or the other way round. Accepting the new quote is itself a requirement on the checklist, so the requirements-met date D also covers it.

The inception date rule needs the business calendar. If D falls on or after the third-last business day of its month, inception moves one month further out (assumption Q8). This is one small, pure function with its own tests.

## 3.4 Event consumers after activation

```mermaid
sequenceDiagram
    autonumber
    participant Relay as Outbox relay (Worker)
    participant MQ as RabbitMQ
    participant Pay as Payments consumer
    participant Rem as Remuneration consumer
    participant DB as PostgreSQL

    Relay->>DB: Read unpublished outbox messages
    Relay->>MQ: Publish policy.incepted
    Relay->>DB: Mark as published
    Note over Relay,MQ: A crash between publish and mark means it is<br/>published again: delivery is at least once

    MQ->>Pay: policy.incepted
    Pay->>DB: Message already in inbox?
    alt Already processed
        Pay-->>MQ: Ack (duplicate ignored)
    else New
        Pay->>DB: One transaction: payment schedule + inbox record
        Pay-->>MQ: Ack
    end

    MQ->>Rem: policy.incepted
    Rem->>DB: Inbox check, then one transaction:
    Note over Rem,DB: Initial commission (3.2% × n × annual premium),<br/>second-year commission due on first anniversary,<br/>DIF 1.2% and Score 1.1% of purchase amount
    Rem-->>MQ: Ack
```

If a consumer fails, the message is not acknowledged and goes back on its queue. After five deliveries RabbitMQ moves it to the dead-letter queue. Because the inbox record is saved in the same transaction as the change, a retry after a partial failure starts clean.

## 3.5 Monthly payment run

```mermaid
sequenceDiagram
    autonumber
    participant Sched as Payment run scheduler (Worker)
    participant Run as Payment run handler
    participant Tax as Tax calculator
    participant DB as PostgreSQL

    Sched->>Sched: Hourly check: is today on or after the instruction date for this month?<br/>(25th or previous business day, minus 2 business days)
    Sched->>Run: Start run for month M (an administrator can also start it through the API)
    Run->>DB: Run for M already exists?
    alt Already run
        Run-->>Sched: Return the existing run. Nothing new is created
    else Not run yet
        Run->>DB: Load income schedules due for month M
        loop Each schedule
            alt No bank account yet
                Run->>Run: Count it, pay nothing this month
            else Bank account recorded
                Run->>Tax: Gross income, annuitant age on the payment date
                Tax-->>Run: Tax with full breakdown (never below nil)
                Run->>Run: Net = gross − tax. Assign a unique payment reference
            end
        end
        Run->>DB: One transaction: run totals + instructions (Queued) + audit entry<br/>+ one outbox work message per instruction
    end
```

- The payment run only **creates** instructions. It never talks to the bank, so a payment outage cannot stop or corrupt the run.
- A run for a given month can only be started once. Starting it again returns the first run. A unique key on the month, and on plan plus month for instructions, holds even if two runs start at the same moment. Because the whole run is one transaction, a crash part-way saves nothing, and the next start runs it cleanly.
- Tax for each payment is worked out for the month the payment is *due*, not the month it is paid. Catch-up payments are therefore taxed correctly (assumption PY5).
- *Design only:* carrying failed months into the next run, and suspension after three consecutive failures.

## 3.6 Payment dispatch

```mermaid
sequenceDiagram
    autonumber
    participant Relay as Outbox relay
    participant Q as Work queue payments.dispatch
    participant Disp as Payment dispatcher (Worker)
    participant DB as PostgreSQL
    participant Bank as Payment capability (simulated)

    Relay->>Q: One message per instruction (payment reference)
    Q->>Disp: Deliver (prefetch limit caps instructions in flight)
    Disp->>DB: Load instruction by payment reference
    alt Status is not Queued (duplicate delivery)
        Disp-->>Q: Ack. Nothing is sent
    else Queued
        Disp->>Bank: Submit instruction with payment reference
        alt Accepted
            Disp->>DB: Sent + audit entry
        else Rejected
            Disp->>DB: Failed + audit entry
        else Timeout after submitting
            Disp->>DB: OutcomeUnknown + audit entry. Never resubmitted automatically
        else Unavailable before submitting
            Disp-->>Q: Not acknowledged: back on the queue, up to the delivery limit,<br/>then dead-lettered. Instruction stays Queued and visible
        end
        Disp-->>Q: Ack only after the outcome is committed
    end
    Bank-->>DB: Later confirmation or return, by payment reference<br/>(POST /payments/{reference}/bank-outcome stands in for the bank's callback)
    Note over DB: Sent → Paid, or Sent → Failed
```

- **A queued instruction is not a paid instruction.** The API reports the real status: `Queued`, `Sent`, `Paid`, `Failed` or `OutcomeUnknown`. The UI never shows a payment as made because a message was queued.
- **A timeout is not proof of failure.** The bank may have processed the payment. The instruction becomes `OutcomeUnknown` and is resolved only by reconciling against the bank by payment reference (*design only*). It is never resent blindly.
- **Duplicates are harmless.** The dispatcher checks the instruction's status in PostgreSQL before sending, and RabbitMQ is never the source of truth for what is owed.
- **No retry storms.** The prefetch limit caps concurrency, and RabbitMQ's delivery limit caps the retries of an "unavailable" payment before it is dead-lettered. *Design only:* retrying with a delay. *Design only:* a circuit breaker that pauses dispatch during an outage, and a controlled, rate-limited resume.

## 3.7 Death notification (Servicing)

```mermaid
sequenceDiagram
    autonumber
    actor Ops as Administrator
    participant API as API (Servicing)
    participant DB as PostgreSQL
    participant MQ as RabbitMQ (via outbox)
    participant Pay as Payments consumer
    participant Clm as Claims consumer
    participant Rem as Remuneration consumer

    Ops->>API: POST /plans/{id}/death-notifications (life, date of death, reported by, channel)
    API->>API: Life is on the plan, date of death not after today, not notified before
    API->>DB: One transaction: death notification + audit entry + outbox life.death-notified
    MQ->>Pay: life.death-notified
    Pay->>DB: Inbox check, then one transaction: schedule stops after the date of death,<br/>Queued payments due after it become Stopped
    MQ->>Clm: life.death-notified (design only)
    Clm->>DB: Open claim with document checklist from claim rules
    MQ->>Rem: life.death-notified (design only)
    Rem->>DB: Last death within 24 months of inception? Recover 50% of initial commission
```

Appendix A4 says payments due after the date of death must be stopped as soon as the notification is received. The Payments consumer therefore stops them for **every** death, including the first death on a joint-life plan:

- **Future months:** the income schedule records the date of death, and every later payment run skips the plan for any payment date after it.
- **Queued payments:** a payment that is created but not yet sent becomes `Stopped`. The dispatcher only sends `Queued` payments, so a dispatch message that arrives later does nothing.
- **Sent payments:** a payment already sent to the bank cannot be recalled. It is an overpayment to recover (*design only*).
- **At the same moment:** if the dispatcher and the death notification change the same payment at once, PostgreSQL's row version makes the second save fail instead of overwriting the first, and that message is retried with the latest status.

*Design only:* what happens to the plan itself. On a joint-life plan the survivor becomes the annuitant and the Income Annuity continues at the chosen percentage once Claims has assessed the death. On the last death the CPLA and CPLC end and the sum assured is claimed. The built plan keeps its `InForce` status.

## 3.8 Lifecycle states

### Quote

```mermaid
stateDiagram-v2
    [*] --> Valid : eligible and priced
    [*] --> ReferredForSpecialQuote : amount above R20m
    Valid --> Accepted : application captured, or new quote accepted
    Accepted --> [*]
    ReferredForSpecialQuote --> [*]
```

A quote that fails eligibility is not saved: the API returns every failed rule instead. Expiry is not a stored state. A quote is expired once today is after its `ExpiryDate` (quote date + 7 days), which is worked out from the date, so no background job is needed.

### Application

```mermaid
stateDiagram-v2
    [*] --> AwaitingRequirements : captured and validated
    AwaitingRequirements --> RequoteRequired : funds cleared after quote expiry
    RequoteRequired --> AwaitingRequirements : new quote accepted
    AwaitingRequirements --> Completed : all requirements met, plan activated
    AwaitingRequirements --> Withdrawn : withdrawn (design only)
    Completed --> [*]
    Withdrawn --> [*]
```

### Plan

```mermaid
stateDiagram-v2
    [*] --> InForce : activated, schedule issued
    InForce --> CancelledInCoolingOff : cancelled within 30 days of schedule (design only)
    InForce --> InForce : first death (joint), income reduced (design only)
    InForce --> GuaranteeRunOff : last death, guaranteed payments remain (design only)
    InForce --> Claim : last death, no guarantee remaining (design only)
    GuaranteeRunOff --> Claim : lump sum and sum assured claimed (design only)
    Claim --> Closed : claim paid (design only)
    CancelledInCoolingOff --> [*]
    Closed --> [*]
```

### Payment instruction

```mermaid
stateDiagram-v2
    [*] --> Queued : created by the monthly payment run
    Queued --> Sent : accepted by the payment capability
    Queued --> Failed : rejected
    Queued --> OutcomeUnknown : timeout after submitting
    Queued --> Stopped : death notified before it was sent
    OutcomeUnknown --> Sent : reconciliation finds it was received (design only)
    OutcomeUnknown --> Failed : reconciliation finds it was not received (design only)
    Sent --> Paid : confirmed
    Sent --> Failed : returned
    Paid --> [*]
    Failed --> [*]
    Stopped --> [*]
```

A payment instruction only exists once the run creates it. What is still owed for a plan lives on its **income schedule**: the run creates an instruction for every schedule that is due that month. Stopping payments after a death (Servicing) stops the schedule, so no later instruction is created, and a `Queued` instruction is stopped before it is sent. *Design only:* retrying a failed month in the next run, and suspending a schedule after three consecutive failures or a missing proof of life. Suspension is a flag on the schedule, not a plan state, so a plan can be in force and suspended at the same time.

## 3.9 Status users can see

Every record exposes its real business status, never an optimistic one:

| Endpoint | Shows |
|---|---|
| `GET /applications`, `GET /plans` | The landing page's lists: applications still in progress, and plans (newest first) |
| `GET /quotes/{id}` | Quote status, expiry date, full pricing breakdown |
| `GET /applications/{id}` | Application status, each requirement (outstanding or completed, and when), funds cleared |
| `GET /plans/{id}` | Plan status, lives, covers and policy numbers, schedule issued date, inception date |
| `GET /plans/{id}/payments` | The income schedule (bank account recorded, date payments stop after a death) and each month's gross, tax with its full calculation, net, payment date and status, including `OutcomeUnknown` and `Stopped` |
| `GET /plans/{id}/remuneration` | Initial and second-year commission, the second-year due date, DIF and Score |
| `GET /payment-runs/{year}/{month}` | The run's dates and totals, and plans not paid for lack of a bank account (administrators only) |
| `GET /plans/{id}/audit` | *Design only:* the plan's audit trail. The entries are already written to the `AuditEntries` table in the same transaction as each change |

Advisers see only their own records (Design 1.4).
