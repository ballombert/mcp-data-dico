#!/usr/bin/env bash
# Execute l'ensemble des tests .NET (unitaires + integration MySQL / SQL Server).
set -euo pipefail
cd "$(dirname "$0")/.."
results="artifacts/test-results"
mkdir -p "$results"
dotnet test DataDico.slnx -c Release --no-build \
  --logger "trx;LogFilePrefix=datadico" --logger "console;verbosity=normal" \
  --results-directory "$results"
