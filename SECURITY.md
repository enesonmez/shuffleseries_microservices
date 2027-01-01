# Security Policy

This policy covers the ShuffleSeries backend: the API Gateway and the services behind it. The mobile app has its own repository and its own policy.

## Supported versions

There is no released version yet. Only the latest state of `master` receives security fixes.

| Version | Supported |
| :--- | :--- |
| `master` | Yes |
| Older commits and other branches | No |

## Reporting a vulnerability

**Do not open an issue, a discussion or a pull request for a vulnerability.** This repository is public.

Use GitHub's private form instead: **[Report a vulnerability](https://github.com/enesonmez/shuffleseries_microservices/security/advisories/new)**. Only the maintainers can read it.

Please include:

- what an attacker could do, and what they need first
- the steps to reproduce it, or a small proof of concept
- the commit, the service and the endpoint
- the `correlationId` from the error response, if there is one

Do not include real personal data, passwords or tokens.

### What happens next

| Step | Target |
| :--- | :--- |
| We confirm that we received the report | 3 business days |
| We tell you whether we can reproduce it, and how severe it is | 10 business days |
| Critical fix, for example account takeover | 7 days after confirmation |
| High severity fix | 30 days after confirmation |
| Medium and low severity fix | 90 days after confirmation |

Severity follows [CVSS 4.0](https://www.first.org/cvss/v4-0/). Please give us up to 90 days before you publish anything. We will agree on the date with you, and credit you if you want that.

## Scope

**In scope:** the services and the Gateway in this repository, authentication and permissions, how data is stored and passed between services, the container images, and the CI setup.

**Out of scope:**

- the default passwords in `.env.example` and the README. They are for a developer's own computer, where every port listens on `127.0.0.1` only
- denial of service, spam and social engineering
- flaws in third-party products such as PostgreSQL or RabbitMQ; report those to them
- reports from automated scanners without a working example

### Good faith research

We will not take action against research that follows this policy. Run the stack on your own computer, use only your own test data, and stop as soon as you see someone else's data.

## How the backend protects data

The reference is the [OWASP API Security Top 10](https://owasp.org/API-Security/). The rules for contributors are in [threat-modeling.md](.agents/rules/threat-modeling.md).

- **Tokens:** refresh tokens are stored only as SHA-256 hashes and change on every use. Using an old one ends all sessions of that user, because it can mean theft. There are two exceptions: a repeat within 30 seconds, which covers a lost answer, and a token whose session was already ended by a sign-out or a password change. Such a token is only refused. Signing out with a token that someone else already continued also ends all sessions.
- **Sign-out and password change:** the Gateway and the services refuse revoked access tokens, through Redis.
- **Passwords:** stored as salted Argon2id hashes, with the cost OWASP recommends.
- **Guessing:** sign-in endpoints and password change accept 20 requests at once from one address (40 at most after a quiet period), then 5 per second (an IPv6 `/64` block counts as one address), and 10 failed sign-ins for one account in 15 minutes lock it for a while. Identity also limits how many passwords it hashes at the same time, so an attack from many addresses does not stop token refresh or guest sessions.
- **Copying the catalog:** one user can send 30 card requests at once, then one every 2 seconds. Many guest accounts raise this limit; creating them is limited per address.
- **Permissions:** the user comes from the verified token, never from the request. Every catalog and shuffle endpoint needs a permission. The library needs only a valid token, because everyone can reach only their own lists.
- **Calls between services:** the Shuffle Engine passes the user's own access token to the library and the ticket service, and each of them checks it again. No internal request carries a user id, and the Gateway has no route to these gRPC endpoints. The token is never written to logs or events.
- **Errors and logs:** clients never see stack traces. Passwords, tokens and email addresses are masked in logs, and error messages do not contain them.
- **Containers:** the services run without root rights.
- **Dependencies:** a known vulnerable package fails the build.

**A limit to know about:** when Redis is down, the check for revoked tokens lets requests through and writes a warning. A stolen access token can then work until it expires, 60 minutes at most by default.

## Secrets

- Real values live in `.env` or HashiCorp Vault, never in git. `.env.example` holds only examples.
- **Change every password from `.env.example` before you open a port to anyone else.** They are public. `JWT_SECRET` has no default, because whoever knows it can sign in as anyone.
- A check runs before every commit and stops it when it finds a secret. Turn it on once per clone:

  ```bash
  git config core.hooksPath .githooks
  ```

  CI repeats it for every new commit. Never skip it with `--no-verify`.
- Development tokens and an old signing secret from before 22 December 2026 are still in the git history. They were replaced and no longer work.

### If a secret leaks

1. **Revoke it first**, at the service that issued it. This repository is public, so assume that someone has already copied it. Deleting the commit is not enough.
2. Create a new one, and store it in `.env` or Vault. A new `JWT_SECRET` signs everyone out.
3. Look at the logs for use you do not recognize.
4. Remove the value from the code.
5. Write down what happened in [lessons.md](docs/lessons.md), without the value.
