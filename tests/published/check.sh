#!/usr/bin/env bash
set -euo pipefail
data=$(mktemp -d)
/opt/datadico/datadico serve --data-dir "$data" --port 5178 >/tmp/out.log 2>&1 &
for _ in $(seq 1 60); do
  if curl -fsS http://127.0.0.1:5178/api/health 2>/dev/null | grep -q '"status":"ok"' \
     && index=$(curl -fsS -H 'Accept: text/html' http://127.0.0.1:5178/) && echo "$index" | grep -q '<div id="app">'; then
    for a in $(echo "$index" | grep -o '/assets/[^"]*'); do curl -fsS -o /dev/null "http://127.0.0.1:5178$a" || { echo "asset KO $a"; exit 1; }; done
    echo "health ok, ui ok, assets ok"; exit 0
  fi
  sleep 1
done
cat /tmp/out.log; exit 1
