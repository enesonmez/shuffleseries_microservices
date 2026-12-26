#!/usr/bin/env python3
"""
ShuffleSeries Economy & API Gateway End-to-End Test Suite (Task 8.1)
Tests ticket balances and rules through the YARP API Gateway (http://localhost:5001) with real accounts from Identity.
Spending is internal gRPC and is covered by the integration tests until the Shuffle Engine uses it (Task 4.2b).
"""

import json
import os
import sys
import time
import urllib.error
import urllib.request
import uuid
from datetime import datetime, timedelta, timezone

from dev_tokens import sign_jwt  # root .env is the single source

GATEWAY_BASE_URL = os.environ.get("GATEWAY_BASE_URL", "http://localhost:5001")
BALANCE = "/api/tickets/balance"
RULES = "/api/tickets/rules"
SYNC_TIMEOUT_SECONDS = 20  # the Outbox of Identity is read every 10 seconds

GREEN, RED, BOLD, RESET = "\033[92m", "\033[91m", "\033[1m", "\033[0m"

results = []


def request(method: str, path: str, token: str = None, body: dict = None):
    req = urllib.request.Request(f"{GATEWAY_BASE_URL}{path}", method=method, data=None if body is None else json.dumps(body).encode())
    if body is not None:
        req.add_header("Content-Type", "application/json")
    if token:
        req.add_header("Authorization", f"Bearer {token}")
    try:
        with urllib.request.urlopen(req, timeout=15) as resp:
            status, content = resp.status, resp.read()
    except urllib.error.HTTPError as err:
        status, content = err.code, err.read()
    try:
        return status, json.loads(content) if content else None
    except json.JSONDecodeError:
        return status, content.decode(errors="replace")


def record(name: str, passed: bool, detail: str = ""):
    print(f"  {GREEN + '✔' if passed else RED + '✘'}{RESET} {name}{f' ({detail})' if detail else ''}")
    results.append(passed)


def check(name: str, method: str, path: str, expected: int, token: str = None, body: dict = None):
    status, content = request(method, path, token, body)
    record(name, status == expected, f"HTTP {status}" if status == expected else f"expected {expected}, got {status}: {content}")
    return content


def balance(token: str) -> dict:
    status, content = request("GET", BALANCE, token)
    if status != 200:
        raise SystemExit(f"GET {BALANCE} returned {status}: {content}")
    return content


def parse(timestamp: str) -> datetime:
    return datetime.fromisoformat(timestamp[:19]).replace(tzinfo=timezone.utc)


def run() -> int:
    print(f"\n{BOLD}Economy E2E{RESET}")

    print(f"\n{BOLD}1. Gateway and access{RESET}")
    check("Health route", "GET", "/economy-api/health/live", 200)
    check("Readiness stays internal", "GET", "/economy-api/health/ready", 404)
    schema = check("OpenAPI schema", "GET", "/economy-api/openapi/v1.json", 200)
    record("Schema lists balance and rules", isinstance(schema, dict) and {BALANCE, RULES} <= set(schema["paths"]))
    some_id = str(uuid.uuid4())
    for label, token in {
        "no token": None,
        "expired token": sign_jwt({"sub": some_id}, ttl_seconds=-60),
        "tampered token": sign_jwt({"sub": some_id})[:-4] + "AAAA",
    }.items():
        check(f"Balance with {label}", "GET", BALANCE, 401, token)
    check("Spending over gRPC is not reachable", "POST", "/economy.v1.TicketGrpc/SpendTicket", 404, sign_jwt({"sub": some_id}))
    check("There is no way to grant tickets", "POST", "/api/tickets/claim-ad-reward", 404, sign_jwt({"sub": some_id}))

    print(f"\n{BOLD}2. Guest{RESET}")
    _, guest_session = request("POST", "/api/auth/guest")
    guest = guest_session["accessToken"]
    record("Rules", check("Rules answer", "GET", RULES, 200, guest) == {
        "guestTickets": 3, "honeymoonDays": 14, "dailyTickets": 15,
        "ratingsPerReward": 3, "ticketsPerReward": 3, "maxRatingTicketsPerDay": 9})
    record("Three tickets, never renewed", balance(guest) == {
        "total": 3, "daily": 3, "earned": 0, "isUnlimited": False, "honeymoonEndsAtUtc": None, "renewsAtUtc": None})

    print(f"\n{BOLD}3. The guest creates an account{RESET}")
    password = f"E2e-{uuid.uuid4().hex[:12]}!"
    status, session = request("POST", "/api/auth/convert-guest", guest, {
        "email": f"economy-{uuid.uuid4().hex[:10]}@example.com", "password": password, "firstName": "Economy", "lastName": "E2E"})
    record("Convert the guest", status == 200, f"HTTP {status} {'' if status == 200 else session}")
    user = session["accessToken"]
    first = balance(user)  # at once: the event of Identity is still in its Outbox
    now = datetime.now(timezone.utc)
    record("Unlimited at once", first["isUnlimited"] is True)
    left = parse(first["honeymoonEndsAtUtc"]) - now
    record("Honeymoon of 14 days", timedelta(days=13, hours=23) < left <= timedelta(days=14, seconds=5), str(left))
    record("Renews at the next UTC midnight", parse(first["renewsAtUtc"]).date() == (now + timedelta(days=1)).date())
    record("A second call does not start it again", balance(user) == first)

    print(f"\n{BOLD}4. The account is deleted{RESET}")
    user_id = session["user"]["id"] if "user" in session else session["userId"]
    status, content = request("DELETE", "/api/auth/account", user, {"password": password})
    record("Delete the account in Identity", status in (200, 204), f"HTTP {status} {content or ''}")
    check("Old token is refused", "GET", BALANCE, 401, user)

    # A token signed for the same user shows what is left. While the old wallet exists, the guest flag cannot turn it into a guest.
    leftover = sign_jwt({"sub": user_id, "is_guest": "true", "iat_ms": int(time.time() * 1000) + 1000})
    started = time.time()
    while balance(leftover)["isUnlimited"] and time.time() - started < SYNC_TIMEOUT_SECONDS:
        time.sleep(0.5)
    record("Wallet of the deleted account is erased", not balance(leftover)["isUnlimited"], f"after {time.time() - started:.1f}s")

    print(f"\n{BOLD}Economy E2E Summary: {sum(results)}/{len(results)} passed.{RESET}")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(run())
