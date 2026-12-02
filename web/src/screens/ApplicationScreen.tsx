import { useState } from "react";
import { api } from "../api";
import { today } from "../format";
import type { Application, User } from "../types";
import { useApi } from "../useApi";
import { useAction } from "../useAction";

// The requirements checklist. The administrator completes it and records cleared funds;
// the plan is activated as soon as the last step is done.
export function ApplicationScreen({ id, user, onOpenPlan }: { id: string; user: User; onOpenPlan: (planId: string) => void }) {
  const { data: application, error, reload } = useApi<Application>(`/applications/${id}`);
  const [clearedOn, setClearedOn] = useState(today());
  const [taxNumber, setTaxNumber] = useState("");
  const action = useAction();
  const isAdministrator = user.role === "Administrator";

  if (error) return <p className="error">{error}</p>;
  if (!application) return <p>Loading…</p>;

  function post(path: string, body?: unknown) {
    action.run(async () => {
      await api<Application>("POST", `/applications/${id}${path}`, body);
      await reload();
    });
  }

  return (
    <section>
      <h2>
        Application <span className="status">{application.status}</span>
      </h2>
      <p className="id">ID {application.id}</p>
      <p>Lives: {application.lives.map((life) => `${life.fullName} (${life.idNumber})`).join(", ")}</p>

      <table>
        <thead>
          <tr><th>Requirement</th><th>For / value</th><th>Completed</th><th /></tr>
        </thead>
        <tbody>
          {application.requirements.map((requirement) => (
            <tr key={requirement.id}>
              <td>{requirement.type}</td>
              <td>{requirement.type === "TAX_NUMBER" ? (application.taxNumber ?? "") : (requirement.personIdNumber ?? "")}</td>
              <td>{requirement.completedOn ?? "Outstanding"}</td>
              <td>
                {/* The tax number requirement is completed by recording the number itself. */}
                {isAdministrator && !requirement.completedOn && requirement.type === "TAX_NUMBER" && (
                  <>
                    <input placeholder="10-digit tax number" value={taxNumber} onChange={(e) => setTaxNumber(e.target.value.trim())} />
                    <button disabled={action.busy || !taxNumber} onClick={() => post("/tax-number", { taxNumber })}>
                      Record
                    </button>
                  </>
                )}
                {isAdministrator && !requirement.completedOn && requirement.type !== "TAX_NUMBER" && requirement.type !== "ACCEPT_NEW_QUOTE" && (
                  <button disabled={action.busy} onClick={() => post(`/requirements/${requirement.id}/complete`)}>
                    Complete
                  </button>
                )}
              </td>
            </tr>
          ))}
          <tr>
            <td>Funds cleared</td>
            <td />
            <td>{application.fundsClearedOn ?? "Outstanding"}</td>
            <td>
              {isAdministrator && !application.fundsClearedOn && (
                <>
                  <input type="date" value={clearedOn} onChange={(e) => setClearedOn(e.target.value)} />
                  <button disabled={action.busy} onClick={() => post("/funds-cleared", { clearedOn })}>
                    Record
                  </button>
                </>
              )}
            </td>
          </tr>
        </tbody>
      </table>

      {application.status === "RequoteRequired" && (
        <p>
          The funds cleared after the quote expired, so a new quote was made at that date's rates (quote {application.newQuoteId}).{" "}
          {user.role === "Adviser" ? (
            <button disabled={action.busy} onClick={() => post("/accept-new-quote")}>
              Accept the new quote
            </button>
          ) : (
            "The adviser must accept it."
          )}
        </p>
      )}

      {application.planId && <button onClick={() => onOpenPlan(application.planId!)}>Open the plan</button>}
      {action.error && <p className="error">{action.error}</p>}
    </section>
  );
}
