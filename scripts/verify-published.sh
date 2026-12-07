#!/usr/bin/env bash
# US-01 CA1 : publie puis lance l'executable sans runtime .NET.
#  - RID de la machine hote : lancement direct ;
#  - linux-x64 : lancement dans debian:bookworm-slim (aucun .NET) via tests/published/Dockerfile.
set -euo pipefail
cd "$(dirname "$0")/.."

case "$(uname -s)-$(uname -m)" in
  Darwin-arm64) host=osx-arm64 ;;
  Darwin-x86_64) host=osx-x64 ;;
  Linux-x86_64) host=linux-x64 ;;
  Linux-aarch64) host=linux-arm64 ;;
  *) host="" ;;
esac
targets=(linux-x64)
[ -n "$host" ] && [ "$host" != linux-x64 ] && targets+=("$host")
scripts/publish.sh "${targets[@]}"

check_health() { # url
  for _ in $(seq 1 60); do
    if body=$(curl -fsS -H 'Accept: application/json' "$1/api/health" 2>/dev/null); then
      if echo "$body" | grep -q '"status":"ok"' && index=$(curl -fsS -H 'Accept: text/html' "$1/") && echo "$index" | grep -q '<div id="app">'; then
        for a in $(echo "$index" | grep -o '/assets/[^"]*'); do curl -fsS -o /dev/null "$1$a" || { echo "asset KO $a"; return 1; }; done
        return 0
      fi
    fi
    sleep 1
  done
  return 1
}

if [ -n "$host" ] && [ "$host" != linux-x64 ]; then
  data=$(mktemp -d); port=5199
  "artifacts/publish/$host/datadico" serve --data-dir "$data" --port $port >"$data/out.log" 2>&1 &
  pid=$!
  trap 'kill $pid 2>/dev/null || true; rm -rf "$data"' EXIT
  check_health "http://127.0.0.1:$port" || { cat "$data/out.log"; echo "ECHEC $host"; exit 1; }
  echo "OK $host"
  kill $pid; wait $pid 2>/dev/null || true
  trap - EXIT; rm -rf "$data"
fi

ctx=$(mktemp -d)
cp artifacts/publish/linux-x64/datadico tests/published/check.sh "$ctx/"
docker build -f tests/published/Dockerfile -t datadico-published "$ctx"
rm -rf "$ctx"
docker run --rm --platform linux/amd64 datadico-published
echo "OK linux-x64 (conteneur sans .NET)"
