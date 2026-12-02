# Assumptions

The appendix leaves some rules open. The assumptions below fill those gaps. Each one is deliberate and covered by tests, so changing one later is a configuration or single-component change.

## General

| # | Assumption |
|---|---|
| G1 | All amounts are in ZAR. Every calculation step that produces a monetary amount is rounded to the cent using **round half away from zero** (e.g. 3,046.525 → 3,046.53). Rates, percentages and factors are not rounded. |
| G2 | Dates are South African calendar dates (Africa/Johannesburg). Time of day plays no role in any rule. |
| G3 | A business day is Monday to Friday, excluding public holidays. The public holiday dates are reference data in configuration, not calculated. |
| G5 | External parties are simulated through API endpoints or stub adapters: the bank (payments and account verification), identity verification, the tax authority, retirement funds and the estate reporting service. The simulated bank answers by the last four digits of the account number: `0000` is rejected, `9999` times out, `8888` is unavailable, and any other number is accepted. The bank's later confirmation (paid or returned) is recorded through an API endpoint that stands in for the bank's callback. |

## Ages

| # | Assumption |
|---|---|
| AG1 | Age next birthday (ANB) = age last birthday + 1. If a person was born on 29 February, their birthday in a non-leap year is taken as 1 March. |
| AG2 | The 55 to 85 entry limits are inclusive and are checked against ANB at the inception date. At quote stage the inception date is not yet known, so the check uses the *expected* inception date (as if all requirements were met on the quote date). It is checked again when the plan is activated, with ages at the actual inception date, by running the product's quote-eligibility rules again. If they fail, the plan does not start: the step that would have started it is rejected with the failed rule and nothing is saved, so the application stays open. Declining or withdrawing it is design only. |
| AG3 | For joint lives, the "younger life" is the life with the later date of birth. |

## Product structure and pricing

The appendix gives no annuity rates, so pricing uses fictional rate tables. The tables are effective-dated, which lets a quote use the rates that apply on a given date.

| # | Assumption |
|---|---|
| P1 | **Net investment** = purchase amount − adviser fee. The adviser fee is at most 2% of the purchase amount. VAT on the fee is not modelled, because the brief gives no rate. |
| P2 | **Sum assured** (CPLC) = net investment. This is the capital that is "preserved". |
| P3 | **CPLC monthly premium** = sum assured ÷ 1,000 × the CPLC premium rate. The rate is per R1,000 of sum assured per month and depends on ANB and single or joint lives. The premium is level for the life of the policy. |
| P4 | The CPLA income is set **exactly equal** to the CPLC monthly premium. The **CPLA purchase price** is then premium × 1,000 ÷ the CPLA annuity rate. The CPLA income is applied directly to the CPLC premium. It is never paid to the client, so the monthly income tax rules apply to the Income Annuity only. |
| P5 | **Income Annuity purchase price** = net investment − CPLA purchase price. |
| P6 | **Gross monthly income** = Income Annuity purchase price ÷ 1,000 × the annuity rate. Every rate depends only on ANB and single or joint lives. |
| P7 | Rates are unisex. For joint lives, rates are looked up using the ANB of the younger life. |
| P8 | *Design only:* guarantee term options of 0, 5 or 10 years, measured from inception. The build prices without a guarantee term. |
| P9 | *Design only:* joint-life continuation options of 100%, 75% or 50%. When the first life dies, the Income Annuity reduces to that percentage. The CPLA always continues at 100% until the last death, because it funds the CPLC premium. |
| P10 | When the last life dies, the CPLA and CPLC end and the CPLC pays the sum assured. If guaranteed payments remain on the Income Annuity, they are paid to the beneficiaries (or the estate) as a single **undiscounted** lump sum. |

## Quotes and onboarding

| # | Assumption |
|---|---|
| Q0 | The quote comes before the application. The brief's rules only work this way round: a quote is valid for seven days, and funds that clear after it expires trigger a re-quote. The adviser quotes, the client accepts, and the application is then captured and validated against the accepted quote. |
| Q1 | A quote is valid up to and including quote date + 7 calendar days. An application can only be captured on a valid quote, and only by the adviser who created it. |
| Q2 | If funds clear after the quote expires, the system creates a new quote using the rates in force on the date the funds cleared. The client must accept the new quote before the application can continue. |
| Q3 | A purchase amount below R250,000 is rejected. Above R20,000,000 the quote is referred for a special quote, which is a manual process, and no automatic terms are given. |
| Q4 | An application has one money type: compulsory or optional. In the design, money type is a single field on the quote, so mixing them in one application is impossible. The build handles compulsory money only (T1a), so it has no money type field yet. |
| Q5 | A sum assured above R5,000,000 adds medical evidence and an underwriting decision to the requirements checklist. Underwriting itself is outside the scope of the build; the decision is recorded as a completed requirement. |
| Q6 | The inception requirements are: identity, address and source-of-funds verification for the owner and every life insured; a tax number for the annuitant; medical evidence and underwriting where Q5 applies; and cleared funds. Bank account verification is **not** an inception requirement. It must be in place before the first payment. |
| Q7 | The **requirements-met date (D)** is the later of the date funds cleared and the date the last requirement was completed. Accepting a new quote counts as a requirement. |
| Q8 | Inception date = the 1st of the month after D. If D falls on or after the third-last business day of its month, inception moves to the 1st of the month after that. |
| Q9 | The plan is activated and the policy schedule issued on date D. The cooling-off period ends 30 calendar days later, inclusive. A cancellation can therefore come before the inception date. |
| Q10 | Cooling-off refund = purchase amount − gross income already paid, exactly as the brief specifies. The adviser fee is therefore refunded to the client as part of the purchase amount, and is recovered from the adviser along with the reversed commission. "Income already paid" means gross income, because tax withheld has already been paid over to the tax authority on the client's behalf. For compulsory money the refund is paid to the retirement fund. |
| Q11 | The annuitant's tax number is captured when the tax-number requirement is completed, and copied to the plan. A South African income tax number has 10 digits; nothing more is validated. It is not written to the audit trail, because it is personal information. |

## Payments

| # | Assumption |
|---|---|
| PY1 | The annuitant is the first life insured. In a joint-life policy, the surviving life becomes the annuitant once the first life dies. Income is paid to the annuitant's verified bank account. The first life is the one the adviser captures first, and it is recorded explicitly on the application and the plan, so it never depends on the order in which the lives are stored or read back. |
| PY2 | The payment for month M is due on the 25th, or on the previous business day if the 25th is not a business day. The payment instruction is sent two business days before the payment date. The first payment month is the inception month. |
| PY3 | The bank change cut-off is five business days before the payment date. New bank details apply to the current month only if they are received before the cut-off *and* verified before the instruction is sent. |
| PY4 | A failed payment is included again in the next monthly run, alongside that month's payment. After three consecutive failed months, payments are suspended. Once new bank details are verified, every unpaid month is paid in the next run. |
| PY5 | Tax on catch-up payments is calculated per original due month, as if each payment had been made on time. |
| PY6 | Proof of life is requested on each policy anniversary at which the annuitant's ANB is 85 or more. If proof is not received within 60 days, payments are suspended (design only). |
| PY7 | Once a death is notified, nothing with a payment date after the date of death is paid: later payment runs skip the plan, and payments already queued but not yet sent to the bank are stopped. Every death stops them, including the first death on a joint-life plan; resuming the survivor's income belongs to Claims (design only). A payment already sent cannot be recalled, so a payment made after the date of death but before the notification is an overpayment to be recovered (design only). |
| PY9 | Bank account verification is design only (PY3). A bank account recorded by an administrator is treated as verified. As the brief requires, the account must be in the annuitant's name: the account holder must match the annuitant's full name, ignoring capitals and extra spaces. |
| PY10 | If income is due but the plan has no bank account yet, the run counts the plan and pays nothing for it that month. Paying the missed month later is design only (PY4). |
| PY11 | The Worker starts each month's run on its instruction date. An administrator can also start a run through the API, for example to run a month early in a demonstration. A month is only ever run once. |
| PY8 | A payment instruction counts as paid only once the payment capability confirms it. If a submission times out, the outcome is recorded as unknown and resolved only by reconciling against the payment capability using the payment reference. It is never resubmitted automatically, because the payment may already have been made. A rejected or returned payment is a known failure and follows PY4. |

## Tax

| # | Assumption |
|---|---|
| T1 | Rebates are based on the annuitant's age (last birthday) on the payment date. |
| T1a | The build handles compulsory money only, where the full gross income is taxable, as in the brief's tax example. Optional money, and T2 to T4 below, are design only. |
| T2 | A tax directive percentage replaces the tax table, even if it gives less tax. A voluntary percentage requested by the annuitant is used only if it produces more tax than the tax table. Both percentages are applied to the taxable monthly income (for optional money, after the exempt capital portion). |
| T3 | Exempt capital portion (optional money only): annual exempt amount = Income Annuity purchase price ÷ life expectancy in years. Life expectancy comes from a fictional table, using the ANB of the younger life at inception. The monthly exempt amount is the annual amount ÷ 12. It is fixed for the life of the policy. Taxable income cannot go below nil. |
| T4 | The guaranteed-payments lump sum is taxed as a whole using the lump-sum table. For optional money, the exempt portion for each remaining month is excluded first. |
| T5 | The CPLC sum assured is not taxed. |
| T6 | The tax table and rebates in appendix A5 apply to every payment month. They are reference data (`reference-data/tax-table.json`), so a new tax year is a new file. Choosing the table by tax year is design only. |

## Intermediary remuneration

| # | Assumption |
|---|---|
| R1 | The "monthly Life Cover premium" in the commission formula is the CPLC monthly premium (P3). The term n uses the ANB of the younger life at inception. |
| R2 | Initial commission is earned at inception. Second-year commission is earned on the first policy anniversary, provided the policy is still in force. |
| R3 | A cancellation within cooling-off reverses all commission. If the last death falls before inception + 24 months, 50% of the initial commission is recovered. |
| R4 | Plan 29's minimum entry age is 55 (ANB), so n can never exceed 25 and the 80% branch is never reached for this product. It is still implemented, because the age limits and commission parameters are product configuration and a future product may reach it. |
| R5 | DIF (1.2%) and Score (1.1%) are calculated on the gross purchase amount at inception. They are recorded as production figures and nothing is paid on them. |

## Servicing

| # | Assumption |
|---|---|
| S1 | Appendix A4 says a death may be reported by anyone, through any channel. An administrator records it, with who reported it and the channel, for one of the lives on the plan. The date of death cannot be after the date it is notified, and a death is recorded once per life. |

## Claims

| # | Assumption |
|---|---|
| C1 | The required claim documents are: a certified death certificate and a completed claim form, plus an identity document and verified bank details for each payee. A police report is required if the death was unnatural. A letter of executorship is required if any payee is the estate. |
| C2 | The 10-business-day decision deadline starts on the date the last required item is received. The lump sum must be paid within 2 business days of the later of approval and the payee's bank verification. |
