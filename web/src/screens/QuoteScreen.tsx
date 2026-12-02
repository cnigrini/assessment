import { useState } from "react";
import { api } from "../api";
import { money } from "../format";
import type { Application, Quote } from "../types";
import { useAction } from "../useAction";

// The adviser quotes Plan 29, then captures the application on the quote.
export function QuoteScreen({ onApplicationCaptured }: { onApplicationCaptured: (applicationId: string) => void }) {
  const [purchaseAmount, setPurchaseAmount] = useState("1000000");
  const [adviserFeePercent, setAdviserFeePercent] = useState("2");
  const [firstDateOfBirth, setFirstDateOfBirth] = useState("1961-06-15");
  const [secondDateOfBirth, setSecondDateOfBirth] = useState("");
  const [quote, setQuote] = useState<Quote | null>(null);
  const action = useAction();

  function createQuote() {
    action.run(async () => {
      setQuote(
        await api<Quote>("POST", "/quotes", {
          productCode: "PLAN-29",
          purchaseAmount: Number(purchaseAmount),
          adviserFeeRate: Number(adviserFeePercent) / 100,
          livesDatesOfBirth: secondDateOfBirth ? [firstDateOfBirth, secondDateOfBirth] : [firstDateOfBirth],
        }),
      );
    });
  }

  return (
    <>
      <section>
        <h2>New quote: Income with Capital Preservation (Plan 29)</h2>
        <div className="form">
          <label>
            Purchase amount (R)
            <input type="number" value={purchaseAmount} onChange={(e) => setPurchaseAmount(e.target.value)} />
          </label>
          <label>
            Adviser fee (%, up to 2)
            <input type="number" step="0.1" value={adviserFeePercent} onChange={(e) => setAdviserFeePercent(e.target.value)} />
          </label>
          <label>
            First life: date of birth
            <input type="date" value={firstDateOfBirth} onChange={(e) => setFirstDateOfBirth(e.target.value)} />
          </label>
          <label>
            Second life: date of birth (joint lives only)
            <input type="date" value={secondDateOfBirth} onChange={(e) => setSecondDateOfBirth(e.target.value)} />
          </label>
        </div>
        <button disabled={action.busy} onClick={createQuote}>
          Get quote
        </button>
        {action.error && <p className="error">{action.error}</p>}
      </section>

      {quote && <QuoteResult quote={quote} />}
      {quote?.status === "Valid" && <CaptureApplication quote={quote} onCaptured={onApplicationCaptured} />}
    </>
  );
}

function QuoteResult({ quote }: { quote: Quote }) {
  if (!quote.pricing) {
    return (
      <section>
        <h2>Quote {quote.status}</h2>
        <p>Amounts above R20,000,000 need a special quote, so no automatic terms are given.</p>
      </section>
    );
  }

  const pricing = quote.pricing;
  return (
    <section>
      <h2>
        Quote <span className="status">{quote.status}</span>
      </h2>
      <p>
        {quote.lives} life, rates from {quote.ratesEffectiveFrom}. Valid until {quote.expiryDate}.
      </p>
      <table>
        <tbody>
          <tr><td>Purchase amount</td><td>{money(quote.purchaseAmount)}</td></tr>
          <tr><td>Adviser fee</td><td>{money(pricing.adviserFee)}</td></tr>
          <tr><td>Net investment and sum assured</td><td>{money(pricing.sumAssured)}</td></tr>
          <tr><td>CPLC monthly premium (paid by the CPLA income)</td><td>{money(pricing.cplcMonthlyPremium)}</td></tr>
          <tr><td>CPLA purchase price</td><td>{money(pricing.cplaPurchasePrice)}</td></tr>
          <tr><td>Income Annuity purchase price</td><td>{money(pricing.incomeAnnuityPurchasePrice)}</td></tr>
          <tr className="total"><td>Gross monthly income</td><td>{money(pricing.grossMonthlyIncome)}</td></tr>
        </tbody>
      </table>
    </section>
  );
}

// For compulsory money the owner is the first life, so the first life's ID number is used as the owner.
function CaptureApplication({ quote, onCaptured }: { quote: Quote; onCaptured: (applicationId: string) => void }) {
  const [names, setNames] = useState(quote.livesDatesOfBirth.map(() => ""));
  const [idNumbers, setIdNumbers] = useState(quote.livesDatesOfBirth.map(() => ""));
  const action = useAction();

  function capture() {
    action.run(async () => {
      const application = await api<Application>("POST", "/applications", {
        quoteId: quote.id,
        ownerIdNumber: idNumbers[0],
        lives: quote.livesDatesOfBirth.map((dateOfBirth, i) => ({ fullName: names[i], idNumber: idNumbers[i], dateOfBirth })),
      });
      onCaptured(application.id);
    });
  }

  return (
    <section>
      <h2>Capture the application</h2>
      {quote.livesDatesOfBirth.map((dateOfBirth, i) => (
        <div className="form" key={i}>
          <label>
            Life {i + 1}: full name
            <input value={names[i]} onChange={(e) => setNames(names.map((name, j) => (j === i ? e.target.value : name)))} />
          </label>
          <label>
            Life {i + 1}: ID number (born {dateOfBirth})
            <input value={idNumbers[i]} onChange={(e) => setIdNumbers(idNumbers.map((id, j) => (j === i ? e.target.value : id)))} />
          </label>
        </div>
      ))}
      <button disabled={action.busy} onClick={capture}>
        Capture application
      </button>
      {action.error && <p className="error">{action.error}</p>}
    </section>
  );
}
