import { useState } from "react";
import { api, setAccessToken } from "./api";
import type { Role, User } from "./types";
import { QuoteScreen } from "./screens/QuoteScreen";
import { ApplicationScreen } from "./screens/ApplicationScreen";
import { PlanScreen } from "./screens/PlanScreen";
import { PaymentRunScreen } from "./screens/PaymentRunScreen";
import { HomeScreen } from "./screens/HomeScreen";

// Which screen is showing. Records are opened by their ID.
export type View =
  | { screen: "quote" }
  | { screen: "application"; id: string }
  | { screen: "plan"; id: string }
  | { screen: "payment-run" }
  | { screen: "home" };

// The demo users configured in the API. Each password is the same as the user name.
const demoUsers = ["adviser1", "adviser2", "admin1"];

export function App() {
  const [user, setUser] = useState<User | null>(null);
  const [view, setView] = useState<View>({ screen: "home" });
  const [signInError, setSignInError] = useState<string | null>(null);

  async function signIn(userName: string) {
    try {
      const token = await api<{ accessToken: string }>("POST", "/auth/token", { userName, password: userName });
      setAccessToken(token.accessToken);
      setUser({ userName, role: roleIn(token.accessToken) });
      setView({ screen: "home" });
      setSignInError(null);
    } catch (e) {
      setSignInError((e as Error).message);
    }
  }

  return (
    <>
      <header>
        <h1>Life Annuities</h1>
        <div className="users">
          Signed in as:
          {demoUsers.map((userName) => (
            <button key={userName} className={user?.userName === userName ? "selected" : ""} onClick={() => signIn(userName)}>
              {userName}
            </button>
          ))}
        </div>
      </header>

      {signInError && <p className="error">{signInError}</p>}

      {!user ? (
        <p className="intro">Choose a demo user to sign in. Advisers quote and apply; the administrator completes requirements, runs payments and records deaths.</p>
      ) : (
        <>
          <nav>
            <button onClick={() => setView({ screen: "home" })}>Home</button>
            {user.role === "Adviser" && <button onClick={() => setView({ screen: "quote" })}>New quote</button>}
            {user.role === "Administrator" && <button onClick={() => setView({ screen: "payment-run" })}>Payment run</button>}
            <span className="role">{user.role}</span>
          </nav>

          <main key={user.userName}>
            {view.screen === "quote" && <QuoteScreen onApplicationCaptured={(id) => setView({ screen: "application", id })} />}
            {view.screen === "application" && <ApplicationScreen id={view.id} user={user} onOpenPlan={(id) => setView({ screen: "plan", id })} />}
            {view.screen === "plan" && <PlanScreen id={view.id} user={user} />}
            {view.screen === "payment-run" && <PaymentRunScreen />}
            {view.screen === "home" && <HomeScreen user={user} onOpen={setView} />}
          </main>
        </>
      )}
    </>
  );
}

// The role is a claim inside the JWT. Reading it only decides which buttons to show;
// the API checks the role again on every request.
function roleIn(token: string): Role {
  const payload = JSON.parse(atob(token.split(".")[1].replace(/-/g, "+").replace(/_/g, "/")));
  return payload.role as Role;
}
