#!/usr/bin/env bash
set -euo pipefail

BLENDER="${BLENDER_PATH:-}"
if [[ -z "$BLENDER" ]]; then
  for c in /Applications/Blender.app/Contents/MacOS/Blender "$(command -v blender || true)"; do
    if [[ -n "$c" && -x "$c" ]]; then BLENDER="$c"; break; fi
  done
fi
if [[ -z "$BLENDER" || ! -x "$BLENDER" ]]; then
  echo "Blender를 찾지 못함. brew install --cask blender 또는 BLENDER_PATH 지정" >&2
  exit 127
fi

usage() {
  cat >&2 <<'USAGE'
사용법:
  tools/blender.sh --version
  tools/blender.sh <script.py> [-- 스크립트 인자...]
  tools/blender.sh <file.blend> <script.py> [-- 스크립트 인자...]
GUI 없이(-b), 공장 초기 설정(--factory-startup), 소리 끔(-noaudio)으로 실행함.
스크립트에서 인자는 sys.argv[sys.argv.index("--") + 1:]로 읽음. 파이썬 오류가 나면 종료 코드 1.
USAGE
  exit 2
}

[[ $# -ge 1 ]] || usage
if [[ "$1" == "--version" ]]; then
  exec "$BLENDER" -b --factory-startup -noaudio --version
fi

blend=()
if [[ "$1" == *.blend ]]; then
  [[ -f "$1" ]] || { echo "파일 없음: $1" >&2; exit 2; }
  blend=("$1")
  shift
fi
[[ $# -ge 1 && "$1" == *.py ]] || usage
script="$1"
shift
[[ -f "$script" ]] || { echo "스크립트 없음: $script" >&2; exit 2; }
if [[ $# -ge 1 && "$1" == "--" ]]; then shift; fi

exec "$BLENDER" -b --factory-startup -noaudio ${blend[@]+"${blend[@]}"} --python-exit-code 1 --python "$script" -- "$@"
