"""Run: python3 -m unittest scripts/test_check_secrets.py"""

import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
from check_secrets import find_secrets  # noqa: E402

LONG = "a1B2" * 12

# Put together here, so that this file does not trip the check itself.
SECRETS = {
    "private key": "-----BEGIN RSA PRIVATE" + " KEY-----",
    "JWT": f"eyJ{LONG}" + f".eyJ{LONG}.{LONG}",
    "GitHub token": "ghp" + f"_{LONG}",
    "Sonar token": "squ" + "_" + "a1" * 20,
    "Vault token": "hvs" + f".{LONG}",
    "AWS key": "AKIA" + "ABCD" * 4,
    "Azure key": "AccountKey" + f"={LONG}",
    "password in an address": "amqp://admin" + ":hunter22@mq",
    "long secret value": "JwtSecret" + f' = "{LONG}"',
}


def added(text: str, path: str = "src/A.cs") -> str:
    return f"+++ b/{path}\n+{text}"


class FindSecretsTests(unittest.TestCase):
    def test_finds_each_kind_without_repeating_the_value(self):
        for kind, text in SECRETS.items():
            with self.subTest(kind):
                found = find_secrets(added(text))
                self.assertIn(f"src/A.cs: {kind}", found)
                self.assertNotIn(LONG, " ".join(found))

    def test_refuses_files_that_hold_secrets(self):
        for path in (".env", "docker/.env.local", "certs/dev.pfx", "http-client.private.env.json"):
            with self.subTest(path):
                self.assertEqual(find_secrets(added("x", path)), [f"{path}: forbidden file"])
        self.assertEqual(find_secrets(added("A=", ".env.example")), [])

    def test_accepts_ordinary_code_and_removed_lines(self):
        for text in (
            '"idToken": "invalid_unverifiable_token"',
            "JWT_SECRET: ${JWT_SECRET:?set it in .env}",
            'connection = $"amqp://{user}:{password}@{host}";',
            "http://localhost:5001/swagger",
        ):
            with self.subTest(text):
                self.assertEqual(find_secrets(added(text)), [])
        self.assertEqual(find_secrets(f"+++ b/src/A.cs\n-{SECRETS['GitHub token']}"), [])


if __name__ == "__main__":
    unittest.main()
