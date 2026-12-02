import { useState } from "react";
import { api } from "../api";
import { money, today } from "../format";
import type { Plan, PlanPayments, Remuneration, User } from "../types";
import { useApi } from "../useApi";
import { useAction } from "../useAction";

// The Worker sets up the income schedule and the remuneration shortly after activation,
// and sends payments to the bank in the background, so this screen refreshes itself.
const refreshEveryMs = 3000;

export function PlanScreen({ id, user }: { id: string; user: User }) {
  const { data: plan, error } = useApi<Plan>(`/plans/${id}`);

  if (error) return <p className="error">{error}</p>;
  if (!plan) return <p>Loading…</p>;

  return (
    <>
      <section>
        <h2>
          Plan <span className="status">{plan.status}</span>
        </h2>
        <p className="id">ID {plan.id}</p>
        <p>
          Lives: {plan.lives.map((life) => `${life.fullName} (${life.idNumber})`).join(", ")}. Schedule issued {plan.scheduleIssuedOn}, inception{" "}
          {plan.inceptionDate}. Sum assured {money(plan.sumAssured)}. Annuitant's tax number {plan.taxNumber ?? "not recorded"}.
        </p>
        <table>
          <thead>
            <tr><th>Policy</th><th>Policy number</th><th>Monthly amount</th></tr>
          </thead>
          <tbody>
            {plan.covers.map((cover) => (
              <tr key={cover.policyNumber}>
                <td>{cover.type}</td>
                <td>{cover.policyNumber}</td>
                <td>{money(cover.monthlyAmount)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </section>

      <RemunerationPanel planId={id} />
      <PaymentsPanel plan={plan} isAdministrator={user.role === "Administrator"} />
    </>
  );
}

function RemunerationPanel({ planId }: { planId: string }) {
  const { data: remuneration } = useApi<Remuneration>(`/plans/${planId}/remuneration`, refreshEveryMs);

  return (
    <section>
      <h2>Adviser remuneration</h2>
      {!remuneration ? (
        <p>Waiting for the Worker to handle policy.incepted…</p>
      ) : (
        <table>
          <tbody>
            <tr><td>Annual premium (monthly CPLC premium × 11.5)</td><td>{money(remuneration.annualPremium)}</td></tr>
            <tr><td>Term n (years)</td><td>{remuneration.termYears}</td></tr>
            <tr><td>Initial commission</td><td>{money(remuneration.initialCommission)}</td></tr>
            <tr><td>Second-year commission, due {remuneration.secondYearCommissionDueOn}</td><td>{money(remuneration.secondYearCommission)}</td></tr>
            <tr><td>DIF (1.2%) / Score (1.1%)</td><td>{money(remuneration.dif)} / {money(remuneration.score)}</td></tr>
          </tbody>
        </table>
      )}
    </section>
  );
}

function PaymentsPanel({ plan, isAdministrator }: { plan: Plan; isAdministrator: boolean }) {
  const { data, reload } = useApi<PlanPayments>(`/plans/${plan.id}/payments`, refreshEveryMs);
  const action = useAction();

  function post(path: string, body: unknown) {
    action.run(async () => {
      await api("POST", path, body);
      await reload();
    });
  }

  if (!data) {
    return (
      <section>
        <h2>Income payments</h2>
        <p>Waiting for the Worker to set up the income schedule…</p>
      </section>
    );
  }

  const schedule = data.schedule;
  return (
    <section>
      <h2>Income payments</h2>
      <p>
        {money(schedule.grossMonthlyIncome)} gross a month from {schedule.firstPaymentMonth}.{" "}
        {schedule.hasBankAccount ? "Bank account recorded." : "No bank account yet, so nothing can be paid."}{" "}
        {schedule.paymentsStopAfter && <strong>Payments stop after {schedule.paymentsStopAfter} (death notified).</strong>}
      </p>

      {data.payments.length === 0 && schedule.hasBankAccount && !schedule.paymentsStopAfter && (
        <p className="hint">
          No payments yet. Start a payment run (as the administrator) for a month from {schedule.firstPaymentMonth.slice(0, 7)} that has not been run
          yet: a month is only run once.
        </p>
      )}

      {data.payments.length > 0 && (
        <table>
          <thead>
            <tr>
              <th>Month</th><th>Paid on</th><th>Age</th><th>Gross</th><th>Tax</th><th>Net</th><th>Status</th><th />
            </tr>
          </thead>
          <tbody>
            {data.payments.map((payment) => (
              <tr key={payment.paymentReference}>
                <td>{payment.dueMonth.slice(0, 7)}</td>
                <td>{payment.paymentDate}</td>
                <td>{payment.ageOnPaymentDate}</td>
                <td>{money(payment.grossIncome)}</td>
                <td>{money(payment.tax)}</td>
                <td>{money(payment.netIncome)}</td>
                <td>
                  <span className="status">{payment.status}</span> {payment.failureReason}
                </td>
                <td>
                  {/* Stands in for the bank's later answer on a payment it accepted. */}
                  {isAdministrator && payment.status === "Sent" && (
                    <>
                      <button onClick={() => post(`/payments/${payment.paymentReference}/bank-outcome`, { paid: true })}>Bank: paid</button>
                      <button onClick={() => post(`/payments/${payment.paymentReference}/bank-outcome`, { paid: false, reason: "Returned by the bank" })}>
                        Bank: returned
                      </button>
                    </>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}

      {isAdministrator && !schedule.hasBankAccount && (
        <BankAccountForm annuitantName={schedule.annuitantName} onSave={(body) => post(`/plans/${plan.id}/bank-account`, body)} />
      )}
      {isAdministrator && !schedule.paymentsStopAfter && <DeathNotificationForm plan={plan} onSave={(body) => post(`/plans/${plan.id}/death-notifications`, body)} />}
      {action.error && <p className="error">{action.error}</p>}
    </section>
  );
}

// Appendix A2: the account must be in the annuitant's name. The API checks it; the form starts with that name.
function BankAccountForm({ annuitantName, onSave }: { annuitantName: string; onSave: (body: unknown) => void }) {
  const [accountHolder, setAccountHolder] = useState(annuitantName);
  const [accountNumber, setAccountNumber] = useState("");
  const [branchCode, setBranchCode] = useState("");

  return (
    <div className="panel">
      <h3>Record the bank account</h3>
      <p className="hint">
        The account must be in the annuitant's name ({annuitantName}). The simulated bank: an account number ending in 0000 is rejected, 9999 times
        out, 8888 is unavailable, any other is accepted.
      </p>
      <div className="form">
        <label>
          Account holder
          <input value={accountHolder} onChange={(e) => setAccountHolder(e.target.value)} />
        </label>
        <label>
          Account number
          <input value={accountNumber} onChange={(e) => setAccountNumber(e.target.value.trim())} />
        </label>
        <label>
          Branch code
          <input value={branchCode} onChange={(e) => setBranchCode(e.target.value.trim())} />
        </label>
      </div>
      <button disabled={!accountHolder || !accountNumber || !branchCode} onClick={() => onSave({ accountHolder, accountNumber, branchCode })}>
        Save bank account
      </button>
    </div>
  );
}

function DeathNotificationForm({ plan, onSave }: { plan: Plan; onSave: (body: unknown) => void }) {
  const [personIdNumber, setPersonIdNumber] = useState(plan.lives[0].idNumber);
  const [dateOfDeath, setDateOfDeath] = useState(today());
  const [reportedBy, setReportedBy] = useState("");
  const [channel, setChannel] = useState("Call centre");

  return (
    <div className="panel">
      <h3>Notify a death</h3>
      <div className="form">
        <label>
          Life
          <select value={personIdNumber} onChange={(e) => setPersonIdNumber(e.target.value)}>
            {plan.lives.map((life) => (
              <option key={life.idNumber} value={life.idNumber}>
                {life.fullName}
              </option>
            ))}
          </select>
        </label>
        <label>
          Date of death
          <input type="date" value={dateOfDeath} onChange={(e) => setDateOfDeath(e.target.value)} />
        </label>
        <label>
          Reported by
          <input value={reportedBy} onChange={(e) => setReportedBy(e.target.value)} />
        </label>
        <label>
          Channel
          <input value={channel} onChange={(e) => setChannel(e.target.value)} />
        </label>
      </div>
      <button onClick={() => onSave({ personIdNumber, dateOfDeath, reportedBy, channel })}>Notify death</button>
    </div>
  );
}
