#!/usr/bin/env python3
"""Refuses secrets.

    python3 scripts/check_secrets.py                      what is about to be committed
    python3 scripts/check_secrets.py --range BASE..HEAD   every commit in the range

Not run over the whole history: development tokens removed in 6c34cf6 are still in it.
"""

import re
import subprocess
import sys
from pathlib import PurePosixPath

FORBIDDEN_FILE = re.compile(
    r"(\.env(\..+)?|.*\.private\.env\.json|credentials\.json|service-account.*\.json"
    r"|google-services\.json|.*\.(pfx|p8|p12|pem|key|jks|keystore|snk))",
    re.IGNORECASE,
)

PATTERNS = {
    "private key": r"-----BEGIN [A-Z ]*PRIVATE KEY-----",
    "JWT": r"\beyJ[\w-]{10,}\.eyJ[\w-]{10,}\.[\w-]{10,}",
    "GitHub token": r"\b(gh[pousr]_[A-Za-z0-9]{36,}|github_pat_\w{40,})",
    "Sonar token": r"\bsq[pua]_[0-9a-f]{40}\b",
    "Sentry token": r"\bsntry[su]_[\w+=/-]{20,}",
    "Vault token": r"\bhvs\.[\w-]{24,}",
    "NuGet key": r"\boy2[a-z0-9]{43}\b",
    "AWS key": r"\b(AKIA|ASIA)[0-9A-Z]{16}\b",
    "Azure key": r"(AccountKey|SharedAccessKey)=[\w+/=]{40,}",
    "Google key": r"\b(AIza[\w-]{35}|GOCSPX-[\w-]{20,})",
    "Stripe or Slack key": r"\b([rs]k_live_[A-Za-z0-9]{16,}|xox[abprs]-[\w-]{10,})",
    "AI provider key": r"\bsk-(ant|proj)-[\w-]{20,}",
    "password in an address": r"://[^\s/:@'\"<>${}]+:[^\s/@'\"<>${}]{3,}@",
    "long secret value": r"(?i)(secret|token|passw(or)?d|api[_-]?key)\w*[\"']?\s*[:=]\s*[\"'](?=[^\"']*\d)[\w+/=.-]{24,}[\"']",
}
COMPILED = {kind: re.compile(pattern) for kind, pattern in PATTERNS.items()}


def find_secrets(diff: str) -> list[str]:
    """Reads a git diff and names each problem by file and kind, never by its value."""
    found: dict[str, None] = {}
    path = ""
    for line in diff.splitlines():
        if line.startswith("+++ "):
            path = line[4:].removeprefix("b/")
            name = PurePosixPath(path).name
            if FORBIDDEN_FILE.fullmatch(name) and name != ".env.example":
                found[f"{path}: forbidden file"] = None
        elif line.startswith("+"):
            for kind, pattern in COMPILED.items():
                if pattern.search(line):
                    found[f"{path}: {kind}"] = None
    return list(found)


def main() -> int:
    if len(sys.argv) == 3 and sys.argv[1] == "--range":
        command = ["git", "log", "--patch", sys.argv[2]]
    else:
        command = ["git", "diff", "--cached"]
    command[2:2] = ["--unified=0", "--no-color", "--no-ext-diff"]
    diff = subprocess.run(command, capture_output=True, check=True).stdout
    found = find_secrets(diff.decode("utf-8", errors="replace"))
    if found:
        print("Possible secrets, stopped:", *found, sep="\n  ", file=sys.stderr)
        print("Remove them. If a real one was ever pushed, revoke it first: SECURITY.md.", file=sys.stderr)
    return 1 if found else 0


if __name__ == "__main__":
    sys.exit(main())
