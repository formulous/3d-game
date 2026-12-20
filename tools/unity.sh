#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PROJECT="${UNITY_PROJECT:-$ROOT/game}"
if [[ -n "${UNITY_PROJECT:-}" ]]; then LOCK="$PROJECT/.unity.lock"; else LOCK="$ROOT/.unity.lock"; fi
HUB="/Applications/Unity/Hub/Editor"

UNITY="${UNITY_PATH:-}"
if [[ -z "$UNITY" ]]; then
  ver="$(ls "$HUB" 2>/dev/null | grep '^6000\.' | sort -V | tail -1 || true)"
  [[ -n "$ver" ]] && UNITY="$HUB/$ver/Unity.app/Contents/MacOS/Unity"
fi
if [[ -z "$UNITY" || ! -x "$UNITY" ]]; then
  echo "Unity 6 에디터를 찾지 못함. Unity Hub로 6000.x를 설치하거나 UNITY_PATH를 지정해야 함" >&2
  exit 127
fi

if [[ "${1:-}" == "--version" ]]; then
  echo "$UNITY"
  exec "$UNITY" -version
fi

waited=0
until mkdir "$LOCK" 2>/dev/null; do
  holder="$(cat "$LOCK/pid" 2>/dev/null || true)"
  if [[ -n "$holder" ]] && ! kill -0 "$holder" 2>/dev/null; then
    rm -f "$LOCK/pid"
    rmdir "$LOCK" 2>/dev/null || true
    continue
  fi
  if (( waited % 30 == 0 )); then
    echo "다른 Unity 실행을 기다리는 중 (pid ${holder:-?}, ${waited}s)" >&2
  fi
  sleep 2
  waited=$((waited + 2))
done
echo $$ > "$LOCK/pid"
trap 'rm -f "$LOCK/pid"; rmdir "$LOCK" 2>/dev/null || true' EXIT

args=(-batchmode -noSound)
create=0
for a in "$@"; do [[ "$a" == "-createProject" ]] && create=1; done
[[ $create == 0 ]] && args+=(-projectPath "$PROJECT")

"$UNITY" "${args[@]}" "$@"
