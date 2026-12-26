#!/usr/bin/env bash
# ==============================================================================
# ShuffleSeries.Microservices - Local CI (pre-PR gate)
# ==============================================================================
# .github/workflows/ci.yml içindeki kapıları SonarQube olmadan, aynı sırayla çalıştırır:
#   gizli bilgi -> format -> restore (NuGet denetimi) -> zafiyet listesi -> build -> testler [-> Docker imajları]
# SDK sürümü global.json ile sabittir; CI da aynı dosyayı okur, böylece analizör sonuçları aynıdır.
#
# Kullanım:  scripts/ci-local.sh            # hızlı kapı
#            scripts/ci-local.sh --docker   # ek olarak beş servis imajını derler
# ==============================================================================

set -euo pipefail
cd "$(dirname "$0")/.."

export DOTNET_NOLOGO=true DOTNET_CLI_TELEMETRY_OPTOUT=1

step() { printf '\n=== %s ===\n' "$1"; }

# global.json'daki SDK kurulu değilse dotnet burada açıklayıcı hatayla durur.
step "SDK"
dotnet --version

if ! docker info >/dev/null 2>&1; then
    echo "HATA: Docker çalışmıyor; entegrasyon testleri (Testcontainers) için gerekli." >&2
    exit 1
fi

step "Gizli bilgi denetimi"
git config core.hooksPath .githooks # her commit'ten önce de çalışsın
python3 -m unittest scripts/test_check_secrets.py
python3 scripts/check_secrets.py --range origin/master..HEAD

step "1/6 Kod formatı (dotnet format --verify-no-changes)"
dotnet format --verify-no-changes

step "2/6 Restore (NU1901-NU1904 zafiyetleri hata sayılır)"
dotnet restore

step "3/6 Zafiyetli paket listesi"
dotnet list package --vulnerable --include-transitive

step "4/6 Build (Release)"
dotnet build --no-restore --configuration Release

step "5/6 Wolverine ön-üretilmiş kod güncelliği"
scripts/wolverine-codegen.sh --check

step "6/6 Birim, mimari ve entegrasyon testleri"
dotnet test --no-build --configuration Release

if [ "${1:-}" = "--docker" ]; then
    for service in Catalog Identity ShuffleEngine UserLibrary Economy ApiGateway; do
        step "Docker imajı: $service"
        docker build -q -f "ShuffleSeries.$service/ShuffleSeries.$service.Api/Dockerfile" -t "shuffleseries-$(echo "$service" | tr '[:upper:]' '[:lower:]'):local" .
    done
fi

printf '\nYerel CI geçti.\n'
