import { useEffect, useState } from "react";
import { api } from "../api";
import { money } from "../format";
import type { PaymentRun } from "../types";
import { useAction } from "../useAction";

// The Worker starts each month's run on its instruction date. For the demo, an administrator can start one early.
// A month is only ever run once, so the screen starts on the first month that has not been run yet.
export function PaymentRunScreen() {
  const [year, setYear] = useState("");
  const [month, setMonth] = useState("");
  const [run, setRun] = useState<PaymentRun | null>(null);
  const action = useAction();

  useEffect(() => {
    firstMonthNotYetRun().then((first) => {
      setYear(String(first.getFullYear()));
      setMonth(String(first.getMonth() + 1));
    });
  }, []);

  function startRun() {
    action.run(async () => setRun(await api<PaymentRun>("POST", "/payment-runs", { year: Number(year), month: Number(month) })));
  }

  return (
    <section>
      <h2>Monthly payment run</h2>
      <p className="hint">
        A month is only ever run once. The month below is the first one not run yet. A plan is paid from its inception month, but only in runs
        made after it has a bank account: months already run are not paid again (catching up missed months is design only).
      </p>
      <div className="form">
        <label>
          Year
          <input type="number" value={year} onChange={(e) => setYear(e.target.value)} />
        </label>
        <label>
          Month
          <input type="number" min="1" max="12" value={month} onChange={(e) => setMonth(e.target.value)} />
        </label>
      </div>
      <button disabled={action.busy || !year || !month} onClick={startRun}>
        Start run
      </button>
      {action.error && <p className="error">{action.error}</p>}

      {run && !run.startedNow && (
        <p className="error">
          {run.dueMonth.slice(0, 7)} was already run on {run.runAt.slice(0, 10)}, so nothing new was created. The figures below are from that run.
          Plans added since then are not paid for this month: choose a month that has not been run.
        </p>
      )}

      {run && (
        <table>
          <tbody>
            <tr><td>Payment date</td><td>{run.paymentDate}</td></tr>
            <tr><td>Instructions sent to the bank on</td><td>{run.instructionDate}</td></tr>
            <tr><td>Payments queued</td><td>{run.instructionCount}</td></tr>
            <tr><td>Plans not paid (no bank account)</td><td>{run.plansWithoutBankAccount}</td></tr>
            <tr><td>Total gross</td><td>{money(run.totalGross)}</td></tr>
            <tr><td>Total tax</td><td>{money(run.totalTax)}</td></tr>
            <tr className="total"><td>Total net</td><td>{money(run.totalNet)}</td></tr>
          </tbody>
        </table>
      )}
    </section>
  );
}

// Looks forward from next month until it finds a month with no run (the API answers 404 for those).
async function firstMonthNotYetRun(): Promise<Date> {
  const candidate = new Date();
  candidate.setDate(1);
  candidate.setMonth(candidate.getMonth() + 1);

  for (let i = 0; i < 36; i++) {
    try {
      await api("GET", `/payment-runs/${candidate.getFullYear()}/${candidate.getMonth() + 1}`);
      candidate.setMonth(candidate.getMonth() + 1);
    } catch {
      return candidate;
    }
  }

  return candidate;
}
