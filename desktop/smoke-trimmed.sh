#!/usr/bin/env bash
# Smoke the already-published trimmed linux-x64 desktop binary under xvfb:
# SQLite migrate, settings JSON, /health, and student HTML host.
# Run after ./desktop/publish.sh (does not publish itself).
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
BIN="$ROOT/artifacts/linux-x64/stepindev-quiz"
PORT="${STEPINDEV_SMOKE_PORT:-18771}"

if [[ ! -x "$BIN" ]]; then
  echo "Missing trimmed binary: $BIN (run ./desktop/publish.sh first)" >&2
  exit 1
fi

if ! command -v xvfb-run >/dev/null 2>&1; then
  echo "xvfb-run is required for headless smoke" >&2
  exit 1
fi

SMOKE_HOME="$(mktemp -d /tmp/stepindev-smoke-XXXX)"
cleanup() {
  if [[ -n "${APP_PID:-}" ]]; then
    kill "$APP_PID" 2>/dev/null || true
    wait "$APP_PID" 2>/dev/null || true
  fi
  rm -rf "$SMOKE_HOME"
}
trap cleanup EXIT

export HOME="$SMOKE_HOME"
DATA="$HOME/.local/share/StepInDev/Quiz"
mkdir -p "$DATA"
cat > "$DATA/settings.json" <<EOF
{
  "ui": {
    "port": $PORT,
    "startWebServerOnLaunch": true,
    "treePaneWidth": 280
  },
  "llm": {
    "baseUrl": "https://example.test/v1",
    "apiKey": "smoke-key",
    "model": "smoke-model"
  }
}
EOF

cd "$ROOT/artifacts/linux-x64"
timeout 40 xvfb-run -a ./stepindev-quiz >"$SMOKE_HOME/app.log" 2>&1 &
APP_PID=$!

for _ in $(seq 1 80); do
  if curl -sf "http://127.0.0.1:$PORT/health" >/dev/null; then
    break
  fi
  sleep 0.25
done

health="$(curl -sf "http://127.0.0.1:$PORT/health")"
test "$health" = '{"status":"ok"}'

health_gz_headers="$(curl -sf -D - -o "$SMOKE_HOME/health.gz" -H "Accept-Encoding: gzip" "http://127.0.0.1:$PORT/health")"
grep -qi '^content-encoding: gzip' <<<"$health_gz_headers"
health_gz="$(curl -sf --compressed -H "Accept-Encoding: gzip" "http://127.0.0.1:$PORT/health")"
test "$health_gz" = '{"status":"ok"}'

player_gz_headers="$(curl -sf -D - -o "$SMOKE_HOME/player.gz" -H "Accept-Encoding: gzip" "http://127.0.0.1:$PORT/player.iife.js?v=1")"
grep -qi '^content-encoding: gzip' <<<"$player_gz_headers"
grep -qi '^vary: .*accept-encoding' <<<"$player_gz_headers"
grep -qi '^cache-control: public, max-age=31536000, immutable' <<<"$player_gz_headers"
cmp -s "$SMOKE_HOME/player.gz" "$ROOT/artifacts/linux-x64/wwwroot/player.iife.js.gz"
curl -sf --compressed -o "$SMOKE_HOME/player.decompressed.js" -H "Accept-Encoding: gzip" "http://127.0.0.1:$PORT/player.iife.js?v=1"
cmp -s "$SMOKE_HOME/player.decompressed.js" "$ROOT/artifacts/linux-x64/wwwroot/player.iife.js"

player_raw_headers="$(curl -sf -D - -o "$SMOKE_HOME/player.raw.js" "http://127.0.0.1:$PORT/player.iife.js?v=1")"
if grep -qi '^content-encoding:' <<<"$player_raw_headers"; then
  echo "Unexpected Content-Encoding on uncompressed fallback" >&2
  exit 1
fi
grep -qi '^vary: .*accept-encoding' <<<"$player_raw_headers"
cmp -s "$SMOKE_HOME/player.raw.js" "$ROOT/artifacts/linux-x64/wwwroot/player.iife.js"

curl -sf -o /dev/null "http://127.0.0.1:$PORT/"
not_found="$(curl -s -o "$SMOKE_HOME/not-found.json" -w "%{http_code}" "http://127.0.0.1:$PORT/api/quizzes/ZZZZZZ")"
test "$not_found" = "404"
grep -q '"error"' "$SMOKE_HOME/not-found.json"

test -f "$DATA/quiz.db"
python3 - <<PY
import json, sqlite3
doc = json.load(open("$DATA/settings.json"))
assert doc["llm"]["model"] == "smoke-model"
assert doc["ui"]["port"] == $PORT
tables = {row[0] for row in sqlite3.connect("$DATA/quiz.db").execute(
    "select name from sqlite_master where type='table'")}
for name in ("Quizzes", "Questions", "Choices", "MarkScales", "QuizAttempts",
             "Crosswords", "CrosswordFolders"):
    assert name in tables, name
print("smoke-trimmed: ok")
PY
