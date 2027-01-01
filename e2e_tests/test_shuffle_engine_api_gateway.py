#!/usr/bin/env python3
"""
ShuffleSeries Shuffle Engine & API Gateway End-to-End Test Suite (Task 4.1, 4.2a, 4.2b)
Tests Shuffle Engine infrastructure, Cold-Start Cache Warming via Catalog gRPC,
RBAC/Security boundaries, Live Event-Driven Choreography (Catalog Outbox -> RabbitMQ -> ShuffleEngine Inbox -> Redis)
the card endpoints of the recommendation engine, and swipes that spend tickets (Economy) and respect the library, through the YARP API Gateway (http://localhost:5001).
"""

import os
import sys
import json
import time
import uuid
import hmac
import hashlib
import base64
import urllib.request
import urllib.error
from concurrent.futures import ThreadPoolExecutor

GATEWAY_BASE_URL = os.environ.get("GATEWAY_BASE_URL", "http://localhost:5001")
from dev_tokens import JWT_SECRET  # root .env is the single source
JWT_ISSUER = "ShuffleSeries.Identity"
JWT_AUDIENCE = "ShuffleSeries.Microservices"

GREEN = "\033[92m"
RED = "\033[91m"
CYAN = "\033[96m"
BOLD = "\033[1m"
RESET = "\033[0m"


def b64url(data: bytes) -> str:
    return base64.urlsafe_b64encode(data).rstrip(b"=").decode("utf-8")


def create_jwt(payload_extra: dict, secret: str = JWT_SECRET, expired: bool = False) -> str:
    now = int(time.time())
    header = {"alg": "HS256", "typ": "JWT"}
    payload = {
        "sub": str(uuid.uuid4()),
        "email": "shuffle-e2e@shuffleseries.com",
        "jti": str(uuid.uuid4()),
        "iat": now - 7200 if expired else now,
        "nbf": now - 7200 if expired else now,
        "exp": now - 3600 if expired else now + 3600,
        "iss": JWT_ISSUER,
        "aud": JWT_AUDIENCE,
        **payload_extra,
    }
    h_b64 = b64url(json.dumps(header).encode("utf-8"))
    p_b64 = b64url(json.dumps(payload, separators=(",", ":")).encode("utf-8"))
    msg = f"{h_b64}.{p_b64}".encode("utf-8")
    sig = b64url(hmac.new(secret.encode("utf-8"), msg, hashlib.sha256).digest())
    return f"{h_b64}.{p_b64}.{sig}"


def create_none_alg_jwt(payload_extra: dict) -> str:
    now = int(time.time())
    header = {"alg": "none", "typ": "JWT"}
    payload = {
        "sub": str(uuid.uuid4()),
        "email": "attacker@evil.com",
        "jti": str(uuid.uuid4()),
        "iat": now,
        "nbf": now,
        "exp": now + 3600,
        "iss": JWT_ISSUER,
        "aud": JWT_AUDIENCE,
        **payload_extra,
    }
    h_b64 = b64url(json.dumps(header).encode("utf-8"))
    p_b64 = b64url(json.dumps(payload, separators=(",", ":")).encode("utf-8"))
    return f"{h_b64}.{p_b64}."


ALL_PERMISSIONS = [
    "catalog:movies:read",
    "catalog:movies:create",
    "catalog:movies:update",
    "catalog:movies:delete",
    "shuffle:basic",
    "shuffle:vip",
]

ADMIN_TOKEN = create_jwt({"role": ["Admin"], "permission": ALL_PERMISSIONS})
STANDARD_TOKEN = create_jwt({"role": ["Standard"], "permission": ["shuffle:basic"]})
GUEST_TOKEN = create_jwt({"role": ["Guest"], "permission": ["shuffle:basic"], "is_guest": "true"})
EXPIRED_TOKEN = create_jwt({"role": ["Admin"], "permission": ALL_PERMISSIONS}, expired=True)
TAMPERED_TOKEN = create_jwt(
    {"role": ["Admin"], "permission": ALL_PERMISSIONS},
    secret="InvalidSecretKeyUsedForTamperVerificationTest!!",
)
NONE_ALG_TOKEN = create_none_alg_jwt({"role": ["Admin"], "permission": ALL_PERMISSIONS})

PREMIUM_TOKEN = create_jwt({"role": ["Premium"], "permission": ["shuffle:basic", "shuffle:vip"]})
NO_SHUFFLE_TOKEN = create_jwt({"role": ["Standard"], "permission": ["catalog:movies:read"]})
TAXONOMY_TOKEN = create_jwt({"role": ["Standard"], "permission": ["catalog:moods:read", "catalog:platforms:read"]})

test_results = []


def request(method: str, path: str, token: str = None, body: dict = None):
    time.sleep(0.02)
    url = f"{GATEWAY_BASE_URL}{path}"
    data = json.dumps(body).encode("utf-8") if body is not None else None
    req = urllib.request.Request(url, data=data, method=method)
    req.add_header("Accept", "application/json, application/problem+json")
    if body is not None:
        req.add_header("Content-Type", "application/json")
    if token:
        req.add_header("Authorization", f"Bearer {token}")

    try:
        with urllib.request.urlopen(req, timeout=15) as resp:
            content = resp.read().decode("utf-8")
            parsed = json.loads(content) if content else None
            return resp.status, parsed, dict(resp.headers)
    except urllib.error.HTTPError as err:
        content = err.read().decode("utf-8")
        try:
            parsed = json.loads(content)
        except Exception:
            parsed = content
        return err.code, parsed, dict(err.headers)
    except Exception as ex:
        return 0, str(ex), {}


def record_result(category: str, name: str, passed: bool, detail: str = ""):
    icon = f"{GREEN}✔{RESET}" if passed else f"{RED}✘{RESET}"
    suffix = f" ({detail})" if detail else ""
    print(f"  {icon} [{category}] {name}{suffix}")
    test_results.append({"category": category, "name": name, "passed": passed})


def test_case(category: str, name: str, method: str, path: str, expected_status: int, token: str = None, body: dict = None, validate_fn=None):
    started = time.time()
    status, resp_body, headers = request(method, path, token=token, body=body)
    elapsed = time.time() - started
    passed = status == expected_status
    detail = f"HTTP {status}"
    if passed and status >= 400 and elapsed > 1:
        # A retry rule meant for queue messages once made every client error take 2.6 seconds
        record_result(category, name, False, f"HTTP {status} took {elapsed:.1f}s, client errors must be answered at once")
        return resp_body, headers
    if passed and validate_fn is not None:
        ok, msg = validate_fn(resp_body, headers)
        passed = ok
        if msg:
            detail = f"{detail} | {msg}"
    elif not passed:
        detail = f"Expected {expected_status}, got {status}: {resp_body}"

    record_result(category, name, passed, detail)
    return resp_body, headers


def wait_for_movie_count(expected: int, timeout: float = 18.0) -> bool:
    deadline = time.time() + timeout
    while time.time() < deadline:
        status, body, _ = request("GET", "/api/shuffle/admin/pool-status", token=ADMIN_TOKEN)
        if status == 200 and body.get("moviesCount") == expected:
            return True
        time.sleep(0.75)
    return False


def has_code(code: str):
    return lambda b, _: (isinstance(b, dict) and b.get("code") == code, f"code={b.get('code') if isinstance(b, dict) else b}")


def deals(expected_ids):
    """The deck holds exactly these titles, each once."""
    def validate(body, _):
        ids = [c["id"] for c in body["cards"]]
        return sorted(ids) == sorted(expected_ids), f"{len(ids)} card(s)"
    return validate


SWIPE = "/api/shuffle/swipe-action"


def swipe(key: str = None, media_id: str = None, action: int = None, new_card_shown: bool = True) -> dict:
    return {"idempotencyKey": key or str(uuid.uuid4()), "mediaId": media_id, "action": action, "newCardShown": new_card_shown}


def has_ticket(spent: bool, total: int):
    return lambda b, _: (b["ticket"] is not None and (b["ticket"]["spent"], b["ticket"]["total"]) == (spent, total), str(b["ticket"]))


def run_swipe_boundary_tests():
    print(f"\n{BOLD}7. Swipe Action: Boundaries{RESET}")
    some_id = str(uuid.uuid4())
    test_case("SWIPE-SECURITY", "No Token -> 401", "POST", SWIPE, 401, body=swipe())
    test_case("SWIPE-SECURITY", "Token without shuffle:basic -> 403", "POST", SWIPE, 403, token=NO_SHUFFLE_TOKEN, body=swipe())
    test_case("SWIPE-SECURITY", "Library gRPC Is Not Reachable -> 404", "POST", "/library.v1.LibraryGrpc/GetSavedTitles", 404, token=STANDARD_TOKEN, body={})
    for name, body in {
        "Empty Key": swipe(key=str(uuid.UUID(int=0))),
        "Nothing Happened": swipe(new_card_shown=False),
        "Card without Action": swipe(media_id=some_id),
        "Action without Card": swipe(action=1),
        "Unknown Action": swipe(media_id=some_id, action=9),
    }.items():
        test_case("SWIPE-VALIDATION", f"{name} -> 400", "POST", SWIPE, 400, token=STANDARD_TOKEN, body=body)


def run_swipe_tests(movies: str, first: str, second: str, gem: str):
    """A real guest (3 tickets) swipes through three movies. Crosses Shuffle Engine, Economy and User Library."""
    _, session, _ = request("POST", "/api/auth/guest")
    guest = session["accessToken"]
    deck, watchlist = f"{movies}&count=5", "/api/library/watchlist"

    test_case("SWIPE", "Drawing Cards Is Free", "GET", deck, 200, token=guest, validate_fn=deals([first, second, gem]))
    spin = swipe()
    test_case("SWIPE", "First Card Takes a Ticket", "POST", SWIPE, 200, token=guest, body=spin, validate_fn=has_ticket(True, 2))
    test_case("SWIPE", "The Same Key Takes No Second Ticket", "POST", SWIPE, 200, token=guest, body=spin, validate_fn=has_ticket(True, 2))
    test_case("SWIPE", "Skipping to the Next Card Takes a Ticket", "POST", SWIPE, 200, token=guest, body=swipe(media_id=first, action=1), validate_fn=has_ticket(True, 1))
    test_case("SWIPE", "The Skipped Card Stays Away", "GET", deck, 200, token=guest, validate_fn=deals([second, gem]))

    # No swipe is reported here: only the library knows about the title
    test_case("SWIPE", "Save a Title (204 NoContent)", "POST", watchlist, 204, token=guest, body={"mediaId": second})
    test_case("SWIPE", "A Saved Title Is Not Dealt", "GET", deck, 200, token=guest, validate_fn=deals([gem]))
    test_case("SWIPE", "Another User Still Gets It", "GET", deck, 200, token=STANDARD_TOKEN, validate_fn=deals([first, second, gem]))
    test_case("SWIPE", "Remove the Title (204 NoContent)", "DELETE", f"{watchlist}/{second}", 204, token=guest)
    test_case("SWIPE", "A Removed Title Is Dealt Again", "GET", deck, 200, token=guest, validate_fn=deals([second, gem]))

    test_case("SWIPE", "Adding to the List Is Free", "POST", SWIPE, 200, token=guest, body=swipe(media_id=second, action=2, new_card_shown=False),
              validate_fn=lambda b, _: (b["ticket"] is None, ""))
    test_case("SWIPE", "The Last Ticket", "POST", SWIPE, 200, token=guest, body=swipe(), validate_fn=has_ticket(True, 0))
    test_case("SWIPE", "No Ticket Left Is an Answer, Not an Error", "POST", SWIPE, 200, token=guest, body=swipe(media_id=gem, action=1), validate_fn=has_ticket(False, 0))
    test_case("SWIPE", "The Wallet Agrees", "GET", "/api/tickets/balance", 200, token=guest, validate_fn=lambda b, _: (b["total"] == 0, str(b["total"])))


def run_card_tests():
    print(f"\n{BOLD}6. Recommendation Engine: Card Endpoints{RESET}")
    cards = "/api/shuffle"
    unknown = str(uuid.uuid4())

    # Boundaries that need no data
    for path in ("movies", "series", "episodes/roulette", "vip-weekend", f"series/{unknown}/episodes", f"similar/{unknown}"):
        test_case("CARDS-SECURITY", f"No Token on {path.split('/')[0]} -> 401", "GET", f"{cards}/{path}?country=TR", 401)
    test_case("CARDS-SECURITY", "Token without shuffle:basic -> 403", "GET", f"{cards}/movies?country=TR", 403, token=NO_SHUFFLE_TOKEN)
    test_case("CARDS-SECURITY", "Standard User on VIP Weekend -> 403", "GET", f"{cards}/vip-weekend?country=TR", 403, token=STANDARD_TOKEN, validate_fn=has_code("PREMIUM_REQUIRED"))
    test_case("CARDS-SECURITY", "Guest User with minRating -> 403", "GET", f"{cards}/movies?minRating=8&country=TR", 403, token=GUEST_TOKEN, validate_fn=has_code("PREMIUM_REQUIRED"))
    for query in ("count=0", "count=6", "platformIds=abc", "year=1700", "&".join(f"excludeIds={uuid.uuid4()}" for _ in range(21))):
        test_case("CARDS-VALIDATION", f"movies?{query[:24]} -> 400", "GET", f"{cards}/movies?{query}&country=TR", 400, token=STANDARD_TOKEN)
    test_case("CARDS-VALIDATION", "Missing Country -> 400", "GET", "/api/shuffle/movies", 400, token=STANDARD_TOKEN)
    test_case("CARDS-VALIDATION", "Unknown Title on Similar -> 404", "GET", f"{cards}/similar/{unknown}?country=TR", 404, token=STANDARD_TOKEN, validate_fn=has_code("SHUFFLE_ITEM_NOT_FOUND"))
    test_case("CARDS-VALIDATION", "Unknown Series -> 404", "GET", f"{cards}/series/{unknown}/episodes?country=TR", 404, token=STANDARD_TOKEN, validate_fn=has_code("SHUFFLE_ITEM_NOT_FOUND"))

    # Seeded catalog: Black Mirror and its standalone episodes
    roulette, headers = test_case(
        "CARDS", "Guest Spins the Episode Roulette (200 OK)", "GET", f"{cards}/episodes/roulette?lang=en&country=TR", 200, token=GUEST_TOKEN,
        validate_fn=lambda b, h: (len(b["cards"]) == 1 and b["cards"][0]["episode"] is not None and h.get("Cache-Control") == "no-store", b["cards"][0]["title"]))
    if isinstance(roulette, dict) and roulette.get("cards"):
        series_id = roulette["cards"][0]["episode"]["seriesId"]
        test_case(
            "CARDS", "Shuffle Only This Series (200 OK)", "GET", f"{cards}/series/{series_id}/episodes?count=3&country=TR", 200, token=STANDARD_TOKEN,
            validate_fn=lambda b, _: (len({c["id"] for c in b["cards"]}) == 3 and all(c["episode"]["seriesId"] == series_id for c in b["cards"]), "3 distinct episodes"))
    test_case("CARDS", "Series Discovery (200 OK)", "GET", f"{cards}/series?country=TR", 200, token=STANDARD_TOKEN, validate_fn=lambda b, _: (len(b["cards"]) == 1, ""))
    test_case("CARDS", "Premium User on VIP Weekend (200 OK)", "GET", f"{cards}/vip-weekend?count=2&country=TR", 200, token=PREMIUM_TOKEN, validate_fn=lambda b, _: (len(b["cards"]) == 2, ""))

    # Own movies, isolated from the rest of the catalog by a release year nothing else uses
    _, moods, _ = request("GET", "/api/catalog/moods", token=TAXONOMY_TOKEN)
    _, platforms, _ = request("GET", "/api/catalog/platforms?country=TR", token=TAXONOMY_TOKEN)
    _, pool, _ = request("GET", "/api/shuffle/admin/pool-status", token=ADMIN_TOKEN)
    mood, (netflix, prime) = moods[0]["id"], [p["id"] for p in platforms[:2]]
    year = 1931
    seed = int(time.time() * 1000) % 8000000 + 1000000
    created = []
    try:
        for i, (rating, votes, platform) in enumerate([(8.8, 900000, netflix), (8.6, 700000, netflix), (7.6, 9000, prime)]):
            body, _ = test_case("CARDS", f"Create Movie {rating}/{votes} (201 Created)", "POST", "/api/catalog/movies", 201, token=ADMIN_TOKEN, body={
                "tmdbId": seed + i, "imdbId": f"tt{seed + i:07d}", "releaseYear": year, "runtimeMinutes": 100,
                "posterUrl": "https://image.tmdb.org/t/p/original/e2e.jpg", "languageCode": "en", "title": f"Cards E2E {seed + i}",
                "overview": "Recommendation engine verification movie.", "director": "E2E", "rating": rating, "voteCount": votes,
                "platforms": [{"platformId": platform, "countryCode": "TR"}], "moodIds": [mood], "genreIds": []})
            if isinstance(body, str):
                created.append(body)

        record_result("CARDS", "New Movies Reached the Pool", len(created) == 3 and wait_for_movie_count(pool["moviesCount"] + 3))
        # Also drops the one-minute in-process index, so the new movies can be dealt right away
        request("POST", "/api/shuffle/admin/warm-cache", token=ADMIN_TOKEN, body={"forceRebuild": True, "triggerReason": "E2E cards"})

        first, second, gem = created
        movies = f"{cards}/movies?year={year}&country=TR"
        test_case("CARDS", "Prefetch of 5 Deals Each Match Once", "GET", f"{movies}&count=5", 200, token=STANDARD_TOKEN, validate_fn=deals(created))
        test_case("CARDS", "Healthy Redis Deals Personal Cards, Not the Fallback", "GET", movies, 200, token=STANDARD_TOKEN, validate_fn=lambda b, _: (b["isFallback"] is False, ""))
        test_case("CARDS", "First Card of a New User Is a Proven Title", "GET", movies, 200, token=GUEST_TOKEN,
                  validate_fn=lambda b, _: (b["cards"][0]["id"] in (first, second), b["cards"][0]["title"]))
        test_case("CARDS", "Platform Filter", "GET", f"{movies}&count=5&platformIds={prime}", 200, token=STANDARD_TOKEN, validate_fn=deals([gem]))
        test_case("CARDS", "excludeIds Skips Cards the Client Holds", "GET", f"{movies}&count=5&excludeIds={first}&excludeIds={second}", 200, token=STANDARD_TOKEN, validate_fn=deals([gem]))
        test_case("CARDS", "Premium minRating Filter", "GET", f"{movies}&count=5&minRating=8", 200, token=PREMIUM_TOKEN, validate_fn=deals([first, second]))
        test_case("CARDS", "Empty Pool Suggests Other Platforms", "GET", f"{movies}&moodId={mood}&platformIds={prime}&excludeIds={gem}", 200, token=STANDARD_TOKEN,
                  validate_fn=lambda b, _: (b["cards"] == [] and b["exhausted"]["otherPlatformsCardCount"] == 2, str(b["exhausted"])))
        test_case("CARDS", "Titles of Another Country Are Never Dealt", "GET", f"{cards}/movies?year={year}&count=5&country=US", 200, token=STANDARD_TOKEN,
                  validate_fn=lambda b, _: (b["cards"] == [] and b["exhausted"]["otherPlatformsCardCount"] == 0, str(b["exhausted"])))
        test_case("CARDS", "Similar Titles Exclude the Title Itself", "GET", f"{cards}/similar/{first}?count=5&country=TR", 200, token=STANDARD_TOKEN,
                  validate_fn=lambda b, _: (len(b["cards"]) >= 2 and first not in [c["id"] for c in b["cards"]], f"{len(b['cards'])} card(s)"))
        run_swipe_tests(movies, first, second, gem)
    finally:
        for movie_id in created:
            test_case("CARDS", "Delete Movie (204 NoContent)", "DELETE", f"/api/catalog/movies/{movie_id}", 204, token=ADMIN_TOKEN)

    record_result("CARDS", "Deleted Movies Left the Pool", wait_for_movie_count(pool["moviesCount"]))
    test_case("CARDS", "Deleted Movies Are Never Dealt", "GET", f"{cards}/movies?year={year}&count=5&country=TR", 200, token=STANDARD_TOKEN, validate_fn=deals([]))

    # Card limiter: 30 at once, then 1 every 2 seconds. Reporting a swipe is not limited by it
    burst_token = create_jwt({"role": ["Standard"], "permission": ["shuffle:basic"]})
    with ThreadPoolExecutor(max_workers=50) as executor:
        statuses = list(executor.map(lambda _: request("GET", f"{cards}/movies?country=TR", token=burst_token)[0], range(45)))
    record_result("CARDS-RATELIMIT", "Burst of 45 Draws Hits the Per-User Limit (429)", set(statuses) == {200, 429} and statuses.count(200) >= 30,
                  f"{statuses.count(200)} x 200, {statuses.count(429)} x 429")
    time.sleep(1.1)  # the general limit of 100 per second starts over
    test_case("CARDS-RATELIMIT", "A Swipe Still Counts After the Limit", "POST", SWIPE, 200, token=burst_token, body=swipe())


def run_all_tests() -> int:
    print(f"\n{BOLD}{CYAN}=== Shuffle Engine & Event Choreography E2E Suite ==={RESET}")

    # 1. Health & OpenAPI Aggregation
    print(f"\n{BOLD}1. Gateway Health Routing & OpenAPI Aggregation{RESET}")
    test_case("HEALTH", "Shuffle Engine Liveness via Gateway (200 OK)", "GET", "/shuffle-api/health/live", 200)
    test_case(
        "OPENAPI",
        "Shuffle Engine OpenAPI Schema via Gateway (200 OK)",
        "GET",
        "/shuffle-api/openapi/v1.json",
        200,
        validate_fn=lambda b, _: (
            isinstance(b, dict) and "/api/shuffle/admin/pool-status" in json.dumps(b),
            "OpenAPI paths verified",
        ),
    )

    # 2. Authentication & RBAC Security Boundaries (OWASP API1/API2/API5)
    print(f"\n{BOLD}2. Edge & Endpoint Security Boundaries (401 / 403 RFC 7807){RESET}")
    test_case("SECURITY", "Missing Token on Pool Status -> 401", "GET", "/api/shuffle/admin/pool-status", 401)
    test_case("SECURITY", "Expired Token on Pool Status -> 401", "GET", "/api/shuffle/admin/pool-status", 401, token=EXPIRED_TOKEN)
    test_case("SECURITY", "Tampered Signature Token -> 401", "GET", "/api/shuffle/admin/pool-status", 401, token=TAMPERED_TOKEN)
    test_case("SECURITY", "Alg=none Forged Token -> 401", "GET", "/api/shuffle/admin/pool-status", 401, token=NONE_ALG_TOKEN)
    test_case("SECURITY", "Guest User on Admin Pool Status -> 403", "GET", "/api/shuffle/admin/pool-status", 403, token=GUEST_TOKEN)
    test_case("SECURITY", "Standard User on Admin Pool Status -> 403", "GET", "/api/shuffle/admin/pool-status", 403, token=STANDARD_TOKEN)
    test_case(
        "SECURITY",
        "Standard User on Admin Warm Cache -> 403",
        "POST",
        "/api/shuffle/admin/warm-cache",
        403,
        token=STANDARD_TOKEN,
        body={"forceRebuild": True},
    )

    # 3. Input Validation (FluentValidation)
    print(f"\n{BOLD}3. Input Validation & Control-Character Defense (400){RESET}")
    test_case(
        "VALIDATION",
        "Oversized TriggerReason (>100 chars) -> 400",
        "POST",
        "/api/shuffle/admin/warm-cache",
        400,
        token=ADMIN_TOKEN,
        body={"forceRebuild": False, "triggerReason": "A" * 105},
    )
    test_case(
        "VALIDATION",
        "NUL-Byte in TriggerReason -> 400",
        "POST",
        "/api/shuffle/admin/warm-cache",
        400,
        token=ADMIN_TOKEN,
        body={"forceRebuild": False, "triggerReason": "bad\u0000input"},
    )

    # 4. Cold-Start / Forced Cache Warming via Catalog gRPC (HTTP/2 h2c)
    print(f"\n{BOLD}4. Catalog gRPC Bulk Cache Warming & Safety Net Verification{RESET}")
    test_case(
        "WARMING",
        "Force Full Cache Warming via Catalog gRPC (200 OK)",
        "POST",
        "/api/shuffle/admin/warm-cache",
        200,
        token=ADMIN_TOKEN,
        body={"forceRebuild": True, "triggerReason": "E2E full sync verification"},
        validate_fn=lambda b, _: (
            isinstance(b, dict)
            and b.get("wasSkipped") is False
            and b.get("moviesSynced", 0) >= 1
            and b.get("seriesSynced", 0) >= 1
            and b.get("standaloneEpisodesSynced", 0) >= 4
            and b.get("safetyNetItemsCount", 0) >= 6,
            f"movies={b.get('moviesSynced')}, series={b.get('seriesSynced')}, episodes={b.get('standaloneEpisodesSynced')}, safetyNet={b.get('safetyNetItemsCount')}",
        ),
    )

    test_case(
        "WARMING",
        "Subsequent Non-Forced Warm Skips Idempotently (200 OK)",
        "POST",
        "/api/shuffle/admin/warm-cache",
        200,
        token=ADMIN_TOKEN,
        body={"forceRebuild": False, "triggerReason": "Idempotent sentinel check"},
        validate_fn=lambda b, _: (
            isinstance(b, dict) and b.get("wasSkipped") is True,
            f"wasSkipped={b.get('wasSkipped')}",
        ),
    )

    baseline_status, _ = test_case(
        "POOL",
        "Get Live Pool Status (200 OK)",
        "GET",
        "/api/shuffle/admin/pool-status",
        200,
        token=ADMIN_TOKEN,
        validate_fn=lambda b, _: (
            isinstance(b, dict)
            and b.get("isWarmed") is True
            and b.get("moviesCount", 0) >= 1
            and b.get("seriesCount", 0) >= 1
            and b.get("standaloneEpisodesCount", 0) >= 4,
            f"isWarmed={b.get('isWarmed')}, movies={b.get('moviesCount')}, episodes={b.get('standaloneEpisodesCount')}",
        ),
    )

    # 5. Live Event-Driven Choreography: Catalog Outbox -> RabbitMQ -> ShuffleEngine Inbox -> Redis
    print(f"\n{BOLD}5. Live Event Choreography (Catalog -> RabbitMQ -> ShuffleEngine Inbox -> Redis){RESET}")
    if isinstance(baseline_status, dict):
        base_movies = baseline_status.get("moviesCount", 0)
        base_sn_movies = baseline_status.get("safetyNetMoviesCount", 0)

        rand_seed = int(time.time() * 1000) % 8000000 + 1000000
        create_movie_body = {
            "tmdbId": rand_seed,
            "imdbId": f"tt{rand_seed:07d}",
            "releaseYear": 2024,
            "runtimeMinutes": 132,
            "posterUrl": "https://image.tmdb.org/t/p/original/dune2.jpg",
            "backdropUrl": "https://image.tmdb.org/t/p/original/dune2-bg.jpg",
            "languageCode": "en",
            "title": f"Dune E2E Sync {rand_seed}",
            "overview": "Live event choreography verification movie.",
            "tagline": "Long live the fighters.",
            "director": "Denis Villeneuve",
            "rating": 8.5,
            "voteCount": 550000,
            "platforms": [],
            "moodIds": [],
            "genreIds": [],
        }

        created_resp, _ = test_case(
            "CHOREOGRAPHY",
            "Create High-Rated Movie in Catalog (201 Created)",
            "POST",
            "/api/catalog/movies",
            201,
            token=ADMIN_TOKEN,
            body=create_movie_body,
        )
        movie_id = created_resp if isinstance(created_resp, str) else None

        if movie_id:
            synced_create = False
            deadline = time.time() + 18.0
            latest_movies = base_movies
            latest_sn = base_sn_movies
            while time.time() < deadline:
                st, body, _ = request("GET", "/api/shuffle/admin/pool-status", token=ADMIN_TOKEN)
                if st == 200 and isinstance(body, dict):
                    latest_movies = body.get("moviesCount", 0)
                    latest_sn = body.get("safetyNetMoviesCount", 0)
                    if latest_movies >= base_movies + 1 and latest_sn >= base_sn_movies + 1:
                        synced_create = True
                        break
                time.sleep(0.75)

            record_result(
                "CHOREOGRAPHY",
                "MediaCreatedEvent Synced to ShuffleEngine Redis Pool & SafetyNet",
                synced_create,
                f"movies {base_movies}->{latest_movies}, safetyNet {base_sn_movies}->{latest_sn}",
            )

            # Delete Movie and verify MediaDeletedEvent cleans Redis Pool & SafetyNet
            test_case(
                "CHOREOGRAPHY",
                "Delete Movie in Catalog (204 NoContent)",
                "DELETE",
                f"/api/catalog/movies/{movie_id}",
                204,
                token=ADMIN_TOKEN,
            )

            synced_delete = False
            deadline = time.time() + 18.0
            while time.time() < deadline:
                st, body, _ = request("GET", "/api/shuffle/admin/pool-status", token=ADMIN_TOKEN)
                if st == 200 and isinstance(body, dict):
                    latest_movies = body.get("moviesCount", 0)
                    latest_sn = body.get("safetyNetMoviesCount", 0)
                    if latest_movies == base_movies and latest_sn == base_sn_movies:
                        synced_delete = True
                        break
                time.sleep(0.75)

            record_result(
                "CHOREOGRAPHY",
                "MediaDeletedEvent Atomically Removed Movie from ShuffleEngine Redis",
                synced_delete,
                f"movies->{latest_movies}, safetyNet->{latest_sn}",
            )

    run_card_tests()
    run_swipe_boundary_tests()

    passed_count = sum(1 for r in test_results if r["passed"])
    total_count = len(test_results)
    print(f"\n{BOLD}Shuffle Engine E2E Summary: {passed_count}/{total_count} passed.{RESET}")
    return 0 if passed_count == total_count else 1


if __name__ == "__main__":
    sys.exit(run_all_tests())
