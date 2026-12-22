#!/usr/bin/env bash
# Regenerates the Wolverine handler code committed under <Service>.Api/Internal/Generated.
# Run it after adding, removing or changing a handler, a message or Wolverine middleware.
#   scripts/wolverine-codegen.sh           rewrite the generated code
#   scripts/wolverine-codegen.sh --check   also fail when the committed code was stale (CI gate)
set -euo pipefail
cd "$(dirname "$0")/.."

# Placeholders, not secrets: codegen only builds the host, it never connects to Vault, PostgreSQL, Redis or RabbitMQ.
export Vault__Enabled=false Vault__Optional=true
export Jwt__Secret=codegen-placeholder-not-a-real-secret-0123456789 Jwt__Issuer=codegen Jwt__Audience=codegen
export ConnectionStrings__Database="Host=localhost;Database=codegen"
export MessageBroker__Username=codegen MessageBroker__Password=codegen
# Neither Development (would run migrations) nor Production (static mode): same as the integration tests.
export ASPNETCORE_ENVIRONMENT=Testing
# Culture-independent output: under tr-TR the generated variable names get a dotless "ı" and differ from CI.
export DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1

# Fail before anything is deleted when the SDK pinned in global.json is not installed.
dotnet --version >/dev/null

for program in ShuffleSeries.*/ShuffleSeries.*.Api/Program.cs; do
  grep -q RunJasperFxCommands "$program" || continue
  api=$(dirname "$program")
  rm -rf "$api/Internal/Generated"
  # Debug on purpose: only Debug references WolverineFx.RuntimeCompilation, which "codegen write" needs.
  dotnet run --project "$api" --configuration Debug --no-launch-profile -- codegen write
done

if [[ "${1:-}" == "--check" ]]; then
  stale=$(git status --porcelain -- ':(glob)**/Internal/Generated/**')
  if [[ -n "$stale" ]]; then
    echo "Wolverine generated code is stale. Run scripts/wolverine-codegen.sh and commit the result:" >&2
    echo "$stale" >&2
    exit 1
  fi
fi
