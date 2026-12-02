import { useState } from "react";
import type { View } from "../App";
import { money } from "../format";
import type { Application, Plan, PlanPayments, User } from "../types";
import { useApi } from "../useApi";

// The landing page: the user's applications in progress and plans.
// An adviser sees only their own; the administrator sees everyone's.
export function HomeScreen({ user, onOpen }: { user: User; onOpen: (view: View) => void }) {
  const whose = user.role === "Adviser" ? "My" : "All";

  return (
    <>
      <ApplicationsInProgress title={`${whose} applications in progress`} onOpen={(id) => onOpen({ screen: "application", id })} />
      <Plans title={`${whose} plans`} onOpen={(id) => onOpen({ screen: "plan", id })} />
      <OpenById onOpen={onOpen} />
    </>
  );
}

function ApplicationsInProgress({ title, onOpen }: { title: string; onOpen: (id: string) => void }) {
  const { data: applications, error } = useApi<Application[]>("/applications");

  return (
    <section>
      <h2>{title}</h2>
      {error && <p className="error">{error}</p>}
      {applications?.length === 0 && <p className="hint">None. Completed applications are listed as plans.</p>}
      {applications && applications.length > 0 && (
        <table>
          <thead>
            <tr><th>Lives</th><th>Status</th><th>Still outstanding</th><th /></tr>
          </thead>
          <tbody>
            {applications.map((application) => (
              <tr key={application.id}>
                <td>{namesOf(application.lives)}</td>
                <td><span className="status">{application.status}</span></td>
                <td>{outstanding(application)}</td>
                <td><button onClick={() => onOpen(application.id)}>Open</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  );
}

function Plans({ title, onOpen }: { title: string; onOpen: (id: string) => void }) {
  const { data: plans, error } = useApi<Plan[]>("/plans");

  return (
    <section>
      <h2>{title}</h2>
      {error && <p className="error">{error}</p>}
      {plans?.length === 0 && <p className="hint">None yet. Run the demo data, or quote and apply.</p>}
      {plans && plans.length > 0 && (
        <table>
          <thead>
            <tr><th>Lives</th><th>Inception</th><th>Gross monthly income</th><th>Latest payment</th><th /></tr>
          </thead>
          <tbody>
            {plans.map((plan) => (
              <tr key={plan.id}>
                <td>{namesOf(plan.lives)}</td>
                <td>{plan.inceptionDate}</td>
                <td>{money(plan.covers.find((cover) => cover.type === "IncomeAnnuity")?.monthlyAmount ?? 0)}</td>
                <td><LatestPayment planId={plan.id} /></td>
                <td><button onClick={() => onOpen(plan.id)}>Open</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  );
}

// Payments belong to the Payments module, so each plan's latest payment is read from its own endpoint.
function LatestPayment({ planId }: { planId: string }) {
  const { data, error } = useApi<PlanPayments>(`/plans/${planId}/payments`);

  // The Worker sets up the income schedule a moment after the plan is activated.
  if (error) return <span className="hint">Not set up yet</span>;
  if (!data) return null;
  if (data.schedule.paymentsStopAfter) return <span className="status">Stopped: death notified</span>;
  if (!data.schedule.hasBankAccount) return <span className="hint">No bank account</span>;

  const latest = data.payments.at(-1);
  if (!latest) return <span className="hint">None yet</span>;

  return (
    <>
      {latest.dueMonth.slice(0, 7)} <span className="status">{latest.status}</span>
    </>
  );
}

function OpenById({ onOpen }: { onOpen: (view: View) => void }) {
  const [id, setId] = useState("");

  return (
    <section>
      <h2>Open a record by ID</h2>
      <div className="form">
        <label>
          Application or plan ID
          <input value={id} onChange={(e) => setId(e.target.value.trim())} />
        </label>
      </div>
      <button disabled={!id} onClick={() => onOpen({ screen: "application", id })}>
        Open application
      </button>
      <button disabled={!id} onClick={() => onOpen({ screen: "plan", id })}>
        Open plan
      </button>
    </section>
  );
}

function namesOf(lives: { fullName: string }[]): string {
  return lives.map((life) => life.fullName).join(" and ");
}

function outstanding(application: Application): string {
  const requirements = application.requirements.filter((requirement) => !requirement.completedOn).length;
  const items = [];
  if (requirements > 0) items.push(`${requirements} requirement${requirements === 1 ? "" : "s"}`);
  if (!application.fundsClearedOn) items.push("cleared funds");
  return items.length > 0 ? items.join(", ") : "Nothing";
}
