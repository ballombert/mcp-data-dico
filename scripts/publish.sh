#!/usr/bin/env bash
# Publie l'executable autonome (single-file, self-contained) pour les RID de l'ADR-0002.
# Usage : scripts/publish.sh [rid...]   (defaut : toutes les cibles)
set -euo pipefail
cd "$(dirname "$0")/.."
rids=("$@")
[ ${#rids[@]} -eq 0 ] && rids=(osx-arm64 osx-x64 linux-x64 linux-arm64 win-x64)

(cd src/DataDico.Web && npm ci && npm run build)
for rid in "${rids[@]}"; do
  echo "==> $rid"
  dotnet publish src/DataDico/DataDico.csproj -c Release -r "$rid" -p:BuildWeb=false -o "artifacts/publish/$rid"
done
