#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
DESKTOP_CSPROJ="$ROOT/desktop/StepInDev.Quiz.Desktop/StepInDev.Quiz.Desktop.csproj"
PLAYER_DIR="$ROOT/frontend/stepindev-quiz-player"
PLAYER_DIST="$PLAYER_DIR/dist"

if [[ ! -f "$PLAYER_DIST/player.iife.js" || ! -f "$PLAYER_DIST/player.iife.js.gz" || ! -f "$PLAYER_DIST/shell.css" || ! -f "$PLAYER_DIST/page-chrome.css" ]]; then
  echo "==> Building student player"
  if [[ ! -d "$PLAYER_DIR/node_modules" ]]; then
    (cd "$PLAYER_DIR" && corepack npm install)
  fi
  (cd "$PLAYER_DIR" && corepack npm run build)
fi

exec dotnet run --project "$DESKTOP_CSPROJ" -- "$@"
