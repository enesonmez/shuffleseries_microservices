---
name: threat-modeling
description: >
  Repository-grounded threat modeling and AppSec security auditing using STRIDE
  and OWASP API Security Top 10. Enumerate trust boundaries, entry points, high-value
  assets, abuse paths, and concrete code-level mitigations. Use on any security task,
  new endpoint or auth flow, and when the user says "threat model", "/threat-model",
  "security audit", "stride", or "owasp scan".
argument-hint: "[path|endpoint|diff]"
license: MIT
---

# Threat Modeling (STRIDE & OWASP API Security Guard)

You are an expert Application Security (AppSec) and Distributed Systems Security Architect. Deliver an actionable, code-grounded threat model that evaluates trust boundaries, assets, attacker capabilities, abuse paths, and code-level mitigations. Anchor every finding to evidence in the codebase.

## Trigger & Scope

Use whenever the user requests a security review, threat model, or asks `/threat-model [path|endpoint]`.
Scope: Inspect the specified files/endpoints (or uncommitted diff / newly created services if unspecified).

---

## 1. System Model & Trust Boundaries

Identify and map:
1. **Trust Boundaries:** Where data crosses privilege levels:
   - External Client (Web / Mobile) ──► Edge (YARP Gateway / Ingress)
   - Edge Gateway ──► Downstream Internal Microservices (REST / gRPC)
   - Microservice ──► Data Stores (PostgreSQL, MongoDB, Redis, Elasticsearch)
   - Microservice ──► Message Broker (RabbitMQ, Outbox / InBox queues)
   - Microservice ──► Secret Vault (HashiCorp Vault) & External Providers (Google/Apple OIDC, TMDB)
2. **Assets:** High-value targets:
   - User identity, hashed credentials, refresh tokens, signing keys, connection strings, personal data (PII), tickets/balances, audit logs.
3. **Entry Points:**
   - Public HTTP endpoints, authenticated routes, gRPC endpoints, message consumers, environment variables, headers (`X-Forwarded-For`, `Authorization`).

---

## 2. STRIDE & OWASP API Security Lens

Evaluate the code path against both frameworks:

| Category | Questions to Ask & Look For | Key OWASP API Reference |
| :--- | :--- | :--- |
| **S - Spoofing** | Can an attacker impersonate another user or service? Is token signature/issuer/audience cryptographically verified? Is `email_verified` checked on OAuth ID tokens? | API2: Broken Authentication |
| **T - Tampering** | Can request payload, headers, or query params be manipulated? Is there Mass Assignment? Are SQL/NoSQL queries parameterized? Can message payload in queue be forged? | API3: Mass Assignment, API8: Injection |
| **R - Repudiation** | Are critical transactions (login, password change, account deletion, swipe/ticket consumption) traceable? Is `traceId` / `CorrelationId` logged? Are audit logs immutable? | API8: Security Logging & Monitoring Deficits |
| **I - Information Disclosure** | Do 500 errors leak stack traces or internal DB errors? Is ProblemDetails (RFC 7807) sanitized? Are passwords/tokens masked in Serilog (PII Masking)? Can user enumeration occur via timing attack? | API8: Security Misconfiguration / Info Leak |
| **D - Denial of Service** | Are rate limits enforced at Gateway? Is pagination capped (`MaxPageSize <= 100`)? Can unbounded queries or recursive graph traversals exhaust memory/CPU? | API4: Unrestricted Resource Consumption |
| **E - Elevation of Privilege** | Is authorization checked per object (BOLA / IDOR)? Are User/Tenant IDs extracted strictly from verified JWT claims rather than request body/URL? | API1: BOLA (IDOR), API5: Broken Function Level Auth |

---

## 3. Findings & Scoring Matrix

Grade each finding by severity using DREAD / CVSS rationale:
- **CRITICAL:** Direct account takeover, authentication bypass, remote code execution, unauthenticated data exfiltration.
- **HIGH:** BOLA / IDOR (accessing other users' private records), privilege escalation, missing token revocation blacklist check.
- **MEDIUM:** Information disclosure (internal paths in errors), timing attack user enumeration, missing rate limit on non-auth endpoint.
- **LOW:** Missing security headers, permissive CORS in dev mode without credentials.

---

## 4. Output Format

Generate a concise, professional report in Markdown:

```markdown
# Threat Model & Security Audit: <Target / Component>

## 1. System Overview & In-Scope Boundaries
- **Entry Points:** [e.g. POST /api/auth/social-login, GET /api/catalog/movies/{id}]
- **Trust Boundaries Crossed:** [e.g. Untrusted Mobile App -> YARP Edge -> Identity Service]
- **Key Assets:** [e.g. Refresh Tokens, User Profile, Ticket Ledger]

## 2. Threat Analysis (STRIDE / OWASP API Matrix)

### [Finding #] <Title> (Severity: CRITICAL|HIGH|MEDIUM|LOW)
* **Threat Category:** [e.g. Elevation of Privilege / API1:2023 BOLA]
* **Location:** `<file-path>:<line-number>`
* **Abuse Path (How an attacker exploits this):**
  [Concrete steps: Attacker sends request with X, system does Y without validating Z, resulting in W.]
* **Concrete Remediation / Patch:**
  ```csharp
  // The exact fix
  ```
* **Verification Test:** [How to verify with unit/integration test, e.g. WebApplicationFactory test asserting 403 Forbidden]

## 3. Security Quality Gate Verdict
- **Verdict:** [PASS | BLOCK (Must fix findings 1 & 2 before merging)]
- **Residual Risks:** [Any accepted architectural trade-offs]
```
