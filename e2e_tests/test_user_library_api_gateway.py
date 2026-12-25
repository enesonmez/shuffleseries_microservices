#!/usr/bin/env python3
"""
ShuffleSeries User Library & API Gateway End-to-End Test Suite (Task 7.1)
Tests the watchlist and the watched list through the YARP API Gateway (http://localhost:5001) with real accounts from
Identity and real titles from Catalog: Catalog gRPC lookup, Catalog/Identity Outbox -> RabbitMQ -> UserLibrary Inbox.
"""

import json
import os
import sys
import time
import urllib.error
import urllib.request
import uuid

from dev_tokens import sign_jwt  # root .env is the single source

GATEWAY_BASE_URL = os.environ.get("GATEWAY_BASE_URL", "http://localhost:5001")
WATCHLIST = "/api/library/watchlist"
WATCHED = "/api/library/watched"
MAX_ERROR_SECONDS = 1  # a retry rule meant for queue messages once made every client error take 2.6 seconds
SYNC_TIMEOUT_SECONDS = 20  # the Outbox of Catalog and Identity is read every 10 seconds

GREEN, RED, BOLD, RESET = "\033[92m", "\033[91m", "\033[1m", "\033[0m"

ADMIN_TOKEN = sign_jwt({
    "sub": str(uuid.uuid4()),
    "role": ["Admin"],
    "permission": [f"catalog:{kind}:{action}" for kind in ("movies", "series", "episodes") for action in ("create", "delete")]
    + ["catalog:associations:manage", "catalog:moods:read", "catalog:platforms:read"],
})

results = []


def request(method: str, path: str, token: str = None, body: dict = None, language: str = "tr"):
    time.sleep(0.02)
    req = urllib.request.Request(f"{GATEWAY_BASE_URL}{path}", method=method, data=None if body is None else json.dumps(body).encode())
    req.add_header("Accept-Language", language)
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


def check(name: str, method: str, path: str, expected: int, token: str = None, body: dict = None, code: str = None):
    started = time.time()
    status, content = request(method, path, token, body)
    elapsed = time.time() - started
    if status != expected:
        record(name, False, f"expected {expected}, got {status}: {content}")
    elif status >= 400 and elapsed > MAX_ERROR_SECONDS:
        record(name, False, f"HTTP {status} took {elapsed:.1f}s, client errors must be answered at once")
    elif code and (not isinstance(content, dict) or content.get("code") != code):
        record(name, False, f"expected code {code}, got {content}")
    else:
        record(name, True, f"HTTP {status}, {elapsed * 1000:.0f} ms")
    return content


def page(token: str, path: str = WATCHLIST, language: str = "tr", country: str = "TR") -> dict:
    status, content = request("GET", f"{path}{'&' if '?' in path else '?'}country={country}", token, language=language)
    if status != 200:
        raise SystemExit(f"GET {path} returned {status}: {content}")
    return content


def ids(token: str, path: str = WATCHLIST) -> list:
    return [item["mediaId"] for item in page(token, path)["items"]]


def eventually(name: str, condition):
    started = time.time()
    while time.time() - started < SYNC_TIMEOUT_SECONDS:
        if condition():
            record(name, True, f"after {time.time() - started:.1f}s")
            return
        time.sleep(0.5)
    record(name, False, f"not within {SYNC_TIMEOUT_SECONDS}s")


def create(path: str, body: dict) -> str:
    status, content = request("POST", f"/api/catalog/{path}", ADMIN_TOKEN, body)
    if status != 201:
        raise SystemExit(f"POST /api/catalog/{path} returned {status}: {content}")
    return content


def media_body(title: str, offset: int, mood_id: str, platform_id: str) -> dict:
    tmdb_id = int(time.time() * 1000) % 8000000 + 1000000 + offset
    return {
        "tmdbId": tmdb_id, "imdbId": f"tt{tmdb_id:07d}", "releaseYear": 2024, "languageCode": "en", "title": title, "overview": "E2E",
        "posterUrl": "https://image.tmdb.org/t/p/original/e2e.jpg", "backdropUrl": "https://image.tmdb.org/t/p/original/e2e-bg.jpg",
        "moodIds": [mood_id], "platforms": [{"platformId": platform_id, "countryCode": "TR"}], "genreIds": [],
    }


def run() -> int:
    print(f"\n{BOLD}User Library E2E{RESET}")

    print(f"\n{BOLD}1. Gateway and access{RESET}")
    check("Health route", "GET", "/library-api/health/live", 200)
    check("Readiness stays internal", "GET", "/library-api/health/ready", 404)
    schema = check("OpenAPI schema", "GET", "/library-api/openapi/v1.json", 200)
    record("Schema lists both lists", {WATCHLIST, WATCHED} <= set(schema["paths"]) if isinstance(schema, dict) else False)
    some_id = str(uuid.uuid4())
    bad_tokens = {
        "no token": None,
        "expired token": sign_jwt({"sub": some_id}, ttl_seconds=-60),
        "tampered token": sign_jwt({"sub": some_id})[:-4] + "AAAA",
    }
    for label, token in bad_tokens.items():
        check(f"List with {label}", "GET", WATCHLIST, 401, token)
    check("Add with no token", "POST", WATCHED, 401, body={"mediaId": some_id})
    check("Delete with no token", "DELETE", f"{WATCHLIST}/{some_id}", 401)

    # Real accounts: a guest and a registered user
    _, guest_session = request("POST", "/api/auth/guest")
    password = f"E2e-{uuid.uuid4().hex[:12]}!"
    _, session = request("POST", "/api/auth/register", body={
        "email": f"library-{uuid.uuid4().hex[:10]}@example.com", "password": password, "firstName": "Library", "lastName": "E2E"})
    guest, user = guest_session["accessToken"], session["accessToken"]

    _, moods = request("GET", "/api/catalog/moods", ADMIN_TOKEN)
    _, platforms = request("GET", "/api/catalog/platforms?country=TR", ADMIN_TOKEN)
    mood_id, platform_id = moods[0]["id"], platforms[0]["id"]
    movie = create("movies", {**media_body("Library Movie", 0, mood_id, platform_id), "runtimeMinutes": 98})
    series = create("series", {**media_body("Library Series", 1, mood_id, platform_id), "seriesType": 1})
    episode_body = {"seriesId": series, "seasonNumber": 1, "languageCode": "en", "overview": "E2E", "runtimeMinutes": 48}
    episode = create("episodes", {**episode_body, "episodeNumber": 1, "title": "Library Episode", "isStandalone": True})
    ordinary = create("episodes", {**episode_body, "episodeNumber": 2, "title": "Ordinary Episode", "isStandalone": False})
    try:
        run_library(user, guest, movie, series, episode, ordinary, mood_id, platform_id)
        run_sync(user, movie, series, episode, password, session)
    finally:
        request("DELETE", f"/api/catalog/movies/{movie}", ADMIN_TOKEN)
        request("DELETE", f"/api/catalog/series/{series}", ADMIN_TOKEN)

    print(f"\n{BOLD}User Library E2E Summary: {sum(results)}/{len(results)} passed.{RESET}")
    return 0 if all(results) else 1


def run_library(user, guest, movie, series, episode, ordinary, mood_id, platform_id):
    print(f"\n{BOLD}2. Watchlist{RESET}")
    empty = page(user)
    record("New user starts empty", (empty["totalCount"], empty["itemsNeededForShuffle"]) == (0, 3))
    check("Add a movie", "POST", WATCHLIST, 204, user, {"mediaId": movie, "moodId": mood_id})
    check("Add a series", "POST", WATCHLIST, 204, user, {"mediaId": series})
    check("Add a standalone episode", "POST", WATCHLIST, 204, user, {"mediaId": episode})
    check("Repeat an add", "POST", WATCHLIST, 204, user, {"mediaId": movie})
    full = page(user)
    record("Newest first, repeated add changes nothing", [i["mediaId"] for i in full["items"]] == [episode, series, movie])
    record("Three titles are enough to shuffle", full["itemsNeededForShuffle"] == 0)
    row = full["items"][2]
    record("Movie row has what the screen shows", (
        row["kind"], row["title"], row["resolvedLanguage"], row["runtimeMinutes"], row["moodId"], row["moodIds"],
        [p["platformId"] for p in row["platforms"]], row["backdropUrl"] is not None, row["episode"],
    ) == (1, "Library Movie", "en", 98, mood_id, [mood_id], [platform_id], True, None), row["title"])
    abroad = page(user, country="US")["items"][2]
    record("Abroad the movie stays listed without links", (abroad["mediaId"], abroad["platforms"]) == (movie, []))
    episode_info = full["items"][0]["episode"]
    record("Episode row names its series", (episode_info["seriesId"], episode_info["seriesTitle"]) == (series, "Library Series"))
    for kind, expected in (("movies", movie), ("series", series), ("episodes", episode)):
        record(f"Filter type={kind}", ids(user, f"{WATCHLIST}?type={kind}") == [expected])
    second = page(user, f"{WATCHLIST}?type=all&page=2&pageSize=2")
    record("Second page", [i["mediaId"] for i in second["items"]] == [movie] and second["totalCount"] == 3 and not second["hasNextPage"])

    print(f"\n{BOLD}3. Moving, deleting and other users{RESET}")
    check("Move to watched", "POST", WATCHED, 204, user, {"mediaId": movie})
    record("Only in watched now", ids(user) == [episode, series] and ids(user, WATCHED) == [movie])
    record("Mood label survives the move", page(user, WATCHED)["items"][0]["moodId"] == mood_id)
    check("Late delete from the watchlist", "DELETE", f"{WATCHLIST}/{movie}", 204, user)
    record("Watched title is still there", ids(user, WATCHED) == [movie])
    check("Move back", "POST", WATCHLIST, 204, user, {"mediaId": movie})
    record("Back on top of the watchlist", ids(user) == [movie, episode, series] and ids(user, WATCHED) == [])
    record("A guest sees none of it", ids(guest) == [])
    check("Guest deletes the user's title", "DELETE", f"{WATCHLIST}/{movie}", 204, guest)
    record("User still has it", movie in ids(user))
    check("Guest marks a title watched directly", "POST", WATCHED, 204, guest, {"mediaId": series})
    record("Guest has a library of its own", ids(guest, WATCHED) == [series])
    for attempt in ("Delete", "Repeat the delete"):
        check(attempt, "DELETE", f"{WATCHED}/{series}", 204, guest)
    record("Guest library is empty again", ids(guest, WATCHED) == [])

    print(f"\n{BOLD}4. Client errors{RESET}")
    check("Unknown title", "POST", WATCHLIST, 404, user, {"mediaId": str(uuid.uuid4())}, code="LIBRARY_MEDIA_NOT_FOUND")
    check("Ordinary episode", "POST", WATCHLIST, 404, user, {"mediaId": ordinary}, code="LIBRARY_MEDIA_NOT_FOUND")
    check("Empty identifier", "POST", WATCHLIST, 400, user, {"mediaId": str(uuid.UUID(int=0))}, code="VALIDATION_ERROR")
    check("Broken identifier", "POST", WATCHED, 400, user, {"mediaId": "abc"})
    check("Unknown type", "GET", f"{WATCHLIST}?type=books&country=TR", 400, user)
    check("Type out of range", "GET", f"{WATCHED}?type=7&country=TR", 400, user, code="VALIDATION_ERROR")
    check("List without a country", "GET", WATCHLIST, 400, user, code="VALIDATION_ERROR")
    check("Delete with a broken identifier", "DELETE", f"{WATCHLIST}/abc", 404, user)


def run_sync(user, movie, series, episode, password, session):
    print(f"\n{BOLD}5. Events from Catalog and Identity{RESET}")
    status, content = request("POST", f"/api/catalog/media/{movie}/translations", ADMIN_TOKEN,
                              {"languageCode": "tr", "title": "Kütüphane Filmi", "overview": "E2E"})
    record("Add a Turkish title in Catalog", status in (200, 201, 204), f"HTTP {status} {content or ''}")
    eventually("Turkish title reaches the list", lambda: page(user)["items"][0]["title"] == "Kütüphane Filmi")
    record("English title is still there", page(user, language="en")["items"][0]["title"] == "Library Movie")

    request("DELETE", f"/api/catalog/series/{series}", ADMIN_TOKEN)
    eventually("Series deleted in Catalog disappears with its episode", lambda: ids(user) == [movie])
    check("Deleted series cannot be added again", "POST", WATCHLIST, 404, sign_jwt({"sub": str(uuid.uuid4())}), {"mediaId": series})

    # The Gateway refuses the old token at once, so a new token for the same user shows what is left
    status, content = request("DELETE", "/api/auth/account", user, {"password": password})
    record("Delete the account in Identity", status in (200, 204), f"HTTP {status} {content or ''}")
    check("Old token is refused", "GET", WATCHLIST, 401, user)
    user_id = session["user"]["id"] if "user" in session else session["userId"]
    eventually("Library of the deleted account is erased",
               lambda: ids(sign_jwt({"sub": user_id, "iat_ms": int(time.time() * 1000) + 1000})) == [])


if __name__ == "__main__":
    sys.exit(run())
