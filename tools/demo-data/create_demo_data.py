"""Creates demo data through the API, so every record passes the same rules, audit trail and Worker as real use.

Start the whole stack first with `docker compose up -d`, then run:
    docker compose --profile demo run --rm demo-data
On its own, `run` starts only the services this container needs, not the frontend, Grafana or pgAdmin.

With Python 3 installed and the API on port 8080, this also works:
    python tools/demo-data/create_demo_data.py

Each run adds a new set of records. Nothing is deleted.
"""

import json
import os
import sys
import time
import urllib.error
import urllib.request
from datetime import date, timedelta

API_URL = os.environ.get("API_URL", "http://localhost:8080")


# ---------------------------------------------------------------- calling the API

class Client:
    def __init__(self, user_name):
        self.user_name = user_name
        self.token = call("POST", "/auth/token", {"userName": user_name, "password": user_name})["accessToken"]

    def get(self, path):
        return call("GET", path, token=self.token)

    def post(self, path, body=None):
        return call("POST", path, body, token=self.token)


def call(method, path, body=None, token=None):
    request = urllib.request.Request(API_URL + path, method=method, data=json.dumps(body or {}).encode())
    request.add_header("Content-Type", "application/json")
    if token:
        request.add_header("Authorization", f"Bearer {token}")

    try:
        with urllib.request.urlopen(request, timeout=30) as response:
            return json.loads(response.read() or "null")
    except urllib.error.HTTPError as error:
        raise RuntimeError(f"{method} {path} failed with {error.code}: {error.read().decode()}") from None


def wait_until(description, check, seconds=60):
    """The Worker updates some records a moment after the API, so wait for them."""
    for _ in range(seconds):
        try:
            result = check()
            if result:
                return result
        except RuntimeError:
            pass
        time.sleep(1)
    raise RuntimeError(f"Timed out waiting for {description}.")


def wait_for_api():
    wait_until("the API to start", lambda: call("GET", "/health")["status"] == "Healthy", seconds=120)


# ---------------------------------------------------------------- the journey

def quote(adviser, amount, *lives, fee_rate=0.02):
    return adviser.post("/quotes", {
        "productCode": "PLAN-29",
        "purchaseAmount": amount,
        "adviserFeeRate": fee_rate,
        "livesDatesOfBirth": [life["dateOfBirth"] for life in lives],
    })


def capture(adviser, amount, *lives):
    """Quote and capture the application. For compulsory money the owner is the first life."""
    new_quote = quote(adviser, amount, *lives)
    return adviser.post("/applications", {"quoteId": new_quote["id"], "ownerIdNumber": lives[0]["idNumber"], "lives": list(lives)})


def complete_requirements(admin, application):
    """Records the tax number with its value, and ticks off every other requirement (the simulated KYC checks)."""
    for requirement in application["requirements"]:
        if requirement["type"] == "TAX_NUMBER":
            admin.post(f"/applications/{application['id']}/tax-number", {"taxNumber": tax_number_for(application)})
        else:
            admin.post(f"/applications/{application['id']}/requirements/{requirement['id']}/complete")


def tax_number_for(application):
    """A fictional 10-digit tax number, made from the first life's ID number."""
    return "0" + application["lives"][0]["idNumber"][:9]


def activate(admin, adviser, amount, *lives):
    """Quote, apply, complete every requirement and clear the funds today. Returns the plan."""
    application = capture(adviser, amount, *lives)
    complete_requirements(admin, application)
    completed = admin.post(f"/applications/{application['id']}/funds-cleared", {"clearedOn": date.today().isoformat()})
    plan = admin.get(f"/plans/{completed['planId']}")

    # The Worker sets up the income schedule from policy.incepted a moment later. Wait for it,
    # so the payment run that follows includes the plan.
    wait_until("the income schedule", lambda: admin.get(f"/plans/{plan['id']}/payments"))
    return plan


def record_bank_account(admin, plan, account_number):
    admin.post(f"/plans/{plan['id']}/bank-account", {
        "accountHolder": plan["lives"][0]["fullName"],
        "accountNumber": account_number,
        "branchCode": "250655",
    })


def first_month_not_yet_run(admin, start):
    """A month is only ever run once, so use the first month from the plans' inception that has no run yet."""
    month = date(start.year, start.month, 1)
    for _ in range(24):
        try:
            admin.get(f"/payment-runs/{month.year}/{month.month}")
        except RuntimeError:
            return month
        month = (month + timedelta(days=32)).replace(day=1)
    raise RuntimeError("Every month for the next two years has already been run.")


def payment_of(admin, plan):
    payments = admin.get(f"/plans/{plan['id']}/payments")["payments"]
    return payments[-1] if payments else None


# ---------------------------------------------------------------- the demo records

# Fictional people. Ages are worked out at inception, so these give ages of about 60 to 70.
JANE = {"fullName": "Jane Mokoena", "idNumber": "6106150123084", "dateOfBirth": "1961-06-15"}
PETER = {"fullName": "Peter van Wyk", "idNumber": "5802105123081", "dateOfBirth": "1958-02-10"}
ANNA = {"fullName": "Anna van Wyk", "idNumber": "6209010456082", "dateOfBirth": "1962-09-01"}
SIPHO = {"fullName": "Sipho Dlamini", "idNumber": "5905255789083", "dateOfBirth": "1959-05-25"}
MARIA = {"fullName": "Maria Pillay", "idNumber": "6311300234085", "dateOfBirth": "1963-11-30"}
JOHN = {"fullName": "John Smith", "idNumber": "5704045678086", "dateOfBirth": "1957-04-04"}
THANDI = {"fullName": "Thandi Nkosi", "idNumber": "6407070345087", "dateOfBirth": "1964-07-07"}
DAVID = {"fullName": "David Botha", "idNumber": "6012120567088", "dateOfBirth": "1960-12-12"}
LINDA = {"fullName": "Linda Naidoo", "idNumber": "5608080678089", "dateOfBirth": "1956-08-08"}


def main():
    wait_for_api()
    adviser1, adviser2, admin = Client("adviser1"), Client("adviser2"), Client("admin1")
    created = []

    # Plans that will be paid in the payment run.
    paid = activate(admin, adviser1, 1_000_000, JANE)
    joint = activate(admin, adviser2, 3_000_000, PETER, ANNA)
    timed_out = activate(admin, adviser1, 750_000, SIPHO)
    rejected = activate(admin, adviser1, 500_000, MARIA)
    record_bank_account(admin, paid, "1234567890")
    record_bank_account(admin, joint, "2345678901")
    record_bank_account(admin, timed_out, "3456789999")  # the simulated bank does not answer: OutcomeUnknown
    record_bank_account(admin, rejected, "4567890000")   # the simulated bank rejects it: Failed

    # A plan whose annuitant has died: nothing after the date of death is paid.
    deceased = activate(admin, adviser1, 800_000, JOHN)
    record_bank_account(admin, deceased, "5678901234")
    admin.post(f"/plans/{deceased['id']}/death-notifications", {
        "personIdNumber": JOHN["idNumber"], "dateOfDeath": date.today().isoformat(), "reportedBy": "Daughter", "channel": "Call centre",
    })
    wait_until("payments to stop after the death", lambda: admin.get(f"/plans/{deceased['id']}/payments")["schedule"]["paymentsStopAfter"])

    # A plan without a bank account: the run counts it but cannot pay it.
    no_bank_account = activate(admin, adviser2, 600_000, THANDI)

    # The monthly payment run, then the bank confirms the payment it accepted.
    month = first_month_not_yet_run(admin, date.fromisoformat(paid["inceptionDate"]))
    run = admin.post("/payment-runs", {"year": month.year, "month": month.month})
    for plan in (paid, joint, timed_out, rejected):
        wait_until("the payment to be sent to the bank", lambda plan=plan: (payment_of(admin, plan) or {}).get("status") not in (None, "Queued"))
    admin.post(f"/payments/{payment_of(admin, paid)['paymentReference']}/bank-outcome", {"paid": True})

    created += [
        ("Plan, payment Paid", "adviser1", paid["id"]),
        ("Plan, joint lives, payment Sent", "adviser2", joint["id"]),
        ("Plan, payment OutcomeUnknown (bank timed out)", "adviser1", timed_out["id"]),
        ("Plan, payment Failed (bank rejected)", "adviser1", rejected["id"]),
        ("Plan, death notified, payments stopped", "adviser1", deceased["id"]),
        ("Plan, no bank account yet", "adviser2", no_bank_account["id"]),
    ]

    # Applications that are not finished.
    waiting = capture(adviser1, 400_000, DAVID)
    created.append(("Application, awaiting requirements", "adviser1", waiting["id"]))

    requote = capture(adviser2, 2_000_000, LINDA)
    complete_requirements(admin, requote)
    late_funds = (date.today() + timedelta(days=10)).isoformat()  # after the quote's 7 days
    admin.post(f"/applications/{requote['id']}/funds-cleared", {"clearedOn": late_funds})
    created.append(("Application, re-quote required (funds cleared after the quote expired)", "adviser2", requote["id"]))

    # A quote above R20m needs a special quote.
    special = quote(adviser1, 25_000_000, JANE)
    created.append(("Quote, referred for a special quote (GET /quotes/{id} in the API)", "adviser1", special["id"]))

    print()
    print(f"Payment run for {run['dueMonth'][:7]}: {run['instructionCount']} payments queued, "
          f"{run['plansWithoutBankAccount']} plan(s) without a bank account.")
    print()
    print("Created (open them in the frontend at http://localhost:8081 under 'Open a record'):")
    for description, owner, record_id in created:
        print(f"  {description:<72} {owner:<9} {record_id}")


if __name__ == "__main__":
    try:
        main()
    except RuntimeError as error:
        print(f"Demo data failed: {error}", file=sys.stderr)
        sys.exit(1)
