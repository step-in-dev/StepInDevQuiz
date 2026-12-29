#!/usr/bin/env bash
# Publish StepInDev.Quiz.Desktop for linux-x64 and/or win-x64 as self-contained
# ReadyToRun single-file builds (native libraries kept beside the executable), then zip each.
# Usage: ./desktop/publish.sh [rid ...]   (defaults to: linux-x64 win-x64)
# Set SKIP_PLAYER_BUILD=1 when frontend/stepindev-quiz-player/dist is already built.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DESKTOP_CSPROJ="$ROOT/desktop/StepInDev.Quiz.Desktop/StepInDev.Quiz.Desktop.csproj"
DESKTOP_ICON_SVG="$ROOT/desktop/StepInDev.Quiz.Desktop/Assets/app-icon.svg"
DESKTOP_ICON_ICO="$ROOT/desktop/StepInDev.Quiz.Desktop/Assets/app-icon.ico"
PLAYER_DIR="$ROOT/frontend/stepindev-quiz-player"
PLAYER_JS="$PLAYER_DIR/dist/player.iife.js"
PLAYER_JS_GZ="$PLAYER_DIR/dist/player.iife.js.gz"
PLAYER_SHELL_CSS="$PLAYER_DIR/dist/shell.css"
PLAYER_PAGE_CHROME_CSS="$PLAYER_DIR/dist/page-chrome.css"
ARTIFACTS_DIR="$ROOT/artifacts"
VERSION="${VERSION:-$(dotnet msbuild "$DESKTOP_CSPROJ" -getProperty:Version -nologo | tr -d '\r')}"

publish_one() {
  local rid="$1"
  local folder_name="$2"
  local out_dir="$ARTIFACTS_DIR/$folder_name"
  local zip_path="$ARTIFACTS_DIR/StepInDev.Quiz-${VERSION}-${rid}.zip"

  echo "==> Publishing $rid -> $out_dir"
  rm -rf "$out_dir"
  mkdir -p "$out_dir"

  dotnet publish "$DESKTOP_CSPROJ" \
    -r "$rid" \
    -c Release \
    --self-contained true \
    -p:PublishSingleFile=true \
    -p:PublishReadyToRun=true \
    -p:PublishTrimmed=true \
    -p:TrimMode=full \
    -p:IncludeNativeLibrariesForSelfExtract=false \
    -p:DebugType=None \
    -p:DebugSymbols=false \
    -o "$out_dir" \
    --nologo

  # Content Link / CopyStudentPlayer land in OutputPath; publish output needs wwwroot explicitly.
  mkdir -p "$out_dir/wwwroot"
  cp -f "$PLAYER_JS" "$out_dir/wwwroot/player.iife.js"
  cp -f "$PLAYER_JS_GZ" "$out_dir/wwwroot/player.iife.js.gz"
  cp -f "$PLAYER_SHELL_CSS" "$out_dir/wwwroot/shell.css"
  cp -f "$PLAYER_PAGE_CHROME_CSS" "$out_dir/wwwroot/page-chrome.css"
  cp -f "$DESKTOP_ICON_SVG" "$out_dir/wwwroot/favicon.svg"
  cp -f "$DESKTOP_ICON_ICO" "$out_dir/wwwroot/favicon.ico"

  # Native package PDBs and unused Windows IIS in-process module still land in the folder; drop them.
  find "$out_dir" -type f -name '*.pdb' -delete
  rm -f "$out_dir/aspnetcorev2_inprocess.dll"

  if [[ "$rid" == linux-* ]] && command -v strip >/dev/null 2>&1; then
    echo "    Stripping unneeded symbols from native libraries"
    find "$out_dir" -name '*.so' -exec strip --strip-unneeded {} +
  fi

  echo "    Creating $zip_path"
  rm -f "$zip_path"
  (
    cd "$out_dir"
    if command -v zip >/dev/null 2>&1; then
      zip -9 -r "$zip_path" .
    elif command -v 7z >/dev/null 2>&1; then
      local win_zip="$zip_path"
      if command -v cygpath >/dev/null 2>&1; then
        win_zip="$(cygpath -w "$zip_path")"
      fi
      7z a -tzip -mx=9 "$win_zip" . >/dev/null
    elif [[ -x "/c/Program Files/7-Zip/7z.exe" ]]; then
      "/c/Program Files/7-Zip/7z.exe" a -tzip -mx=9 "$(cygpath -w "$zip_path")" . >/dev/null
    else
      echo "zip or 7z is required to create $zip_path" >&2
      exit 1
    fi
  )
}

if [[ "${SKIP_PLAYER_BUILD:-0}" != "1" ]]; then
  echo "==> Building student player"
  if [[ ! -d "$PLAYER_DIR/node_modules" ]]; then
    (cd "$PLAYER_DIR" && corepack npm install)
  fi
  (cd "$PLAYER_DIR" && corepack npm run build)
fi
test -f "$PLAYER_JS" || {
  echo "Student player build missing: $PLAYER_JS" >&2
  exit 1
}
test -f "$PLAYER_JS_GZ" || {
  echo "Student player build missing: $PLAYER_JS_GZ" >&2
  exit 1
}
test -f "$PLAYER_SHELL_CSS" || {
  echo "Student player build missing: $PLAYER_SHELL_CSS" >&2
  exit 1
}
test -f "$PLAYER_PAGE_CHROME_CSS" || {
  echo "Student player build missing: $PLAYER_PAGE_CHROME_CSS" >&2
  exit 1
}
test -f "$DESKTOP_ICON_SVG" || {
  echo "Desktop app icon missing: $DESKTOP_ICON_SVG" >&2
  exit 1
}
test -f "$DESKTOP_ICON_ICO" || {
  echo "Desktop app icon missing: $DESKTOP_ICON_ICO" >&2
  exit 1
}

mkdir -p "$ARTIFACTS_DIR"

RIDS=("$@")
if [[ "${#RIDS[@]}" -eq 0 ]]; then
  RIDS=(linux-x64 win-x64)
fi

for rid in "${RIDS[@]}"; do
  publish_one "$rid" "$rid"
done

echo "==> Done"
printf '    Folders:'
for rid in "${RIDS[@]}"; do printf ' %s/%s' "$ARTIFACTS_DIR" "$rid"; done
echo
printf '    Zips:'
for rid in "${RIDS[@]}"; do printf ' %s/StepInDev.Quiz-%s-%s.zip' "$ARTIFACTS_DIR" "$VERSION" "$rid"; done
echo
