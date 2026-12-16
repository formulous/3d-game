#!/usr/bin/env bash
set -uo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
LOG_DIR="${TMPDIR:-/tmp}/g-game-build"
mkdir -p "$LOG_DIR"
SETTINGS="game/ProjectSettings/ProjectSettings.asset"

restore_preloaded() {
  cd "$ROOT" || return
  local diff
  diff="$(git diff -U0 -- "$SETTINGS" | grep -E '^[+-][^+-]' || true)"
  [[ -z "$diff" ]] && return
  if ! grep -qvE 'preloadedAssets|^\+  - \{fileID' <<<"$diff"; then
    git checkout -- "$SETTINGS"
    echo "[build-mac] ProjectSettings preloadedAssets 임시 변경을 되돌림" >&2
  else
    echo "[build-mac] ProjectSettings에 다른 변경도 있어 되돌리지 않음" >&2
  fi
}

for attempt in 1 2; do
  log="$LOG_DIR/build-$attempt.log"
  "$ROOT/tools/unity.sh" -quit -executeMethod Game.EditorTools.BuildScript.BuildMac "$@" -logFile - >"$log" 2>&1
  rc=$?
  restore_preloaded
  grep -E "error CS|\[BuildScript\]" "$log" | sort -u
  if [[ $rc -eq 0 ]] && grep -q "\[BuildScript\] succeeded" "$log"; then
    exit 0
  fi
  if grep -qE "Segmentation fault|Obtained [0-9]+ stack frames" "$log"; then
    echo "[build-mac] 에디터 크래시(rc=$rc, 시도 $attempt). 로그: $log" >&2
    grep -m3 -E "Burst|Crash" "$log" >&2 || true
    continue
  fi
  echo "[build-mac] 빌드 실패(rc=$rc). 로그: $log" >&2
  exit 1
done
echo "[build-mac] 두 번 모두 크래시" >&2
exit 1
