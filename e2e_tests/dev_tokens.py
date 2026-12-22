#!/usr/bin/env python3
"""
Local development secrets and JWT helper (single source: root .env).

- E2E suites import JWT_SECRET / REDIS_PASSWORD from here instead of hardcoding them.
- Run directly to (re)generate short-lived tokens for the *.http collections:
      python3 e2e_tests/dev_tokens.py
  writes <repo>/http-client.private.env.json (git-ignored); pick the "dev" environment in the IDE.
"""
import base64
import hashlib
import hmac
import json
import os
import time
import uuid

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def env_value(key: str) -> str:
    """Environment variable first, then the root .env file. Fails loudly: no built-in fallback secrets."""
    if os.environ.get(key):
        return os.environ[key]
    try:
        with open(os.path.join(REPO_ROOT, ".env"), encoding="utf-8") as env_file:
            for line in env_file:
                name, sep, value = line.strip().partition("=")
                if sep and name == key and value:
                    return value
    except FileNotFoundError:
        pass
    raise SystemExit(f"{key} is not set: export it or define it in {REPO_ROOT}/.env")


JWT_SECRET = env_value("JWT_SECRET")
REDIS_PASSWORD = env_value("REDIS_PASSWORD")

HTTP_TOKEN_PROFILES = {
    "AdminToken": {
        "sub": "11111111-1111-1111-1111-111111111111",
        "email": "admin@shuffleseries.com",
        "role": [
            "Admin"
        ],
        "permission": [
            "catalog:movies:read",
            "catalog:movies:create",
            "catalog:movies:update",
            "catalog:movies:delete",
            "catalog:series:read",
            "catalog:series:create",
            "catalog:series:update",
            "catalog:series:delete",
            "catalog:episodes:read",
            "catalog:episodes:create",
            "catalog:episodes:update",
            "catalog:episodes:delete",
            "catalog:platforms:read",
            "catalog:platforms:create",
            "catalog:platforms:update",
            "catalog:platforms:delete",
            "catalog:moods:read",
            "catalog:moods:create",
            "catalog:moods:update",
            "catalog:moods:delete",
            "catalog:genres:read",
            "catalog:genres:create",
            "catalog:genres:update",
            "catalog:genres:delete",
            "catalog:media:update-platforms",
            "catalog:media:update-moods",
            "catalog:media:update-genres",
            "catalog:media:update-translations",
            "catalog:admin-media:read"
        ]
    },
    "PremiumToken": {
        "sub": "22222222-2222-2222-2222-222222222222",
        "email": "premium@shuffleseries.com",
        "role": [
            "Premium"
        ],
        "permission": [
            "shuffle:basic",
            "shuffle:vip"
        ]
    },
    "StandardToken": {
        "sub": "33333333-3333-3333-3333-333333333333",
        "email": "standard@shuffleseries.com",
        "role": [
            "Standard"
        ],
        "permission": [
            "catalog:platforms:read",
            "catalog:series:read"
        ]
    },
    "GuestToken": {
        "sub": "44444444-4444-4444-4444-444444444444",
        "email": "guest@shuffleseries.com",
        "role": [
            "Guest"
        ],
        "permission": [
            "catalog:platforms:read"
        ]
    }
}


def _b64url(data: bytes) -> str:
    return base64.urlsafe_b64encode(data).rstrip(b"=").decode("utf-8")


def sign_jwt(claims: dict, ttl_seconds: int = 8 * 3600) -> str:
    now = int(time.time())
    payload = {
        "iss": "ShuffleSeries.Identity",
        "aud": "ShuffleSeries.Microservices",
        "jti": str(uuid.uuid4()),
        "nbf": now,
        "iat": now,
        "exp": now + ttl_seconds,
        **claims,
    }
    signing_input = ".".join(_b64url(json.dumps(part).encode("utf-8")) for part in ({"alg": "HS256", "typ": "JWT"}, payload))
    signature = hmac.new(JWT_SECRET.encode("utf-8"), signing_input.encode("ascii"), hashlib.sha256).digest()
    return f"{signing_input}.{_b64url(signature)}"


if __name__ == "__main__":
    target = os.path.join(REPO_ROOT, "http-client.private.env.json")
    with open(target, "w", encoding="utf-8") as out:
        json.dump({"dev": {name: sign_jwt(claims) for name, claims in HTTP_TOKEN_PROFILES.items()}}, out, indent=2)
    print(f"Wrote {target} (tokens valid for 8 hours)")
