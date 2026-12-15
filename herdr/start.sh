#!/usr/bin/env bash
set -euo pipefail

export PATH="/opt/homebrew/bin:$HOME/.local/bin:/usr/local/bin:/usr/bin:/bin:/usr/sbin:/sbin:$PATH"

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
LABEL="g-game"
ROLES=(g-director g-designer g-gameplay g-system g-qa)
REMOTE_ROLE="g-director"
STATE="$ROOT/herdr/.sessions"
PROJECT_DIR="$HOME/.claude/projects/${ROOT//[^a-zA-Z0-9]/-}"

command -v herdr >/dev/null || { echo "herdr 미설치: brew install herdr" >&2; exit 1; }
command -v jq >/dev/null || { echo "jq 필요" >&2; exit 1; }
command -v claude >/dev/null || { echo "claude 미설치" >&2; exit 1; }

if ! herdr workspace list >/dev/null 2>&1; then
  echo "herdr 서버 기동"
  nohup herdr server >/dev/null 2>&1 &
  for _ in $(seq 1 30); do
    herdr workspace list >/dev/null 2>&1 && break
    sleep 1
  done
  herdr workspace list >/dev/null 2>&1 || { echo "herdr 서버 기동 실패" >&2; exit 1; }
fi

mkdir -p "$STATE"

new_pane_id() { jq -r '.result.pane.pane_id // .result.root_pane.pane_id // empty'; }

workspace_id() {
  herdr workspace list | jq -r --arg l "$LABEL" '[.result.workspaces[] | select(.label == $l) | .workspace_id][0] // empty'
}

pane_field() {
  herdr pane list --workspace "$WS" | jq -r --arg l "$1" --arg f "$2" '[.result.panes[] | select(.label == $l) | .[$f]][0] // empty'
}

WS="$(workspace_id)"
if [[ -z "$WS" ]]; then
  ws_json="$(herdr workspace create --cwd "$ROOT" --label "$LABEL" --no-focus)"
  WS="$(jq -r '.result.workspace.workspace_id' <<<"$ws_json")"
  p_director="$(new_pane_id <<<"$ws_json")"
  p_gameplay="$(herdr pane split "$p_director" --direction right --cwd "$ROOT" --no-focus | new_pane_id)"
  p_designer="$(herdr pane split "$p_director" --direction down --cwd "$ROOT" --no-focus | new_pane_id)"
  p_systems="$(herdr pane split "$p_gameplay" --direction down --cwd "$ROOT" --no-focus | new_pane_id)"
  p_qa="$(herdr pane split "$p_designer" --direction right --cwd "$ROOT" --no-focus | new_pane_id)"
  herdr pane rename "$p_director" g-director >/dev/null
  herdr pane rename "$p_designer" g-designer >/dev/null
  herdr pane rename "$p_gameplay" g-gameplay >/dev/null
  herdr pane rename "$p_systems" g-system >/dev/null
  herdr pane rename "$p_qa" g-qa >/dev/null
  echo "workspace 생성: $WS"
else
  echo "workspace 재사용: $WS"
fi

ensure_pane() {
  local name="$1" pane base
  pane="$(pane_field "$name" pane_id)"
  if [[ -z "$pane" ]]; then
    base="$(herdr pane list --workspace "$WS" | jq -r '.result.panes[0].pane_id')"
    pane="$(herdr pane split "$base" --direction down --cwd "$ROOT" --no-focus | new_pane_id)"
    herdr pane rename "$pane" "$name" >/dev/null
  fi
  echo "$pane"
}

session_args() {
  local name="$1" id
  if [[ -s "$STATE/$name" ]]; then
    id="$(cat "$STATE/$name")"
  else
    id="$(uuidgen | tr 'A-Z' 'a-z')"
    echo "$id" > "$STATE/$name"
  fi
  if [[ -f "$PROJECT_DIR/$id.jsonl" ]]; then
    echo "--resume $id"
  else
    echo "--session-id $id"
  fi
}

BLOCKED=0

start_agent() {
  local name="$1" pane out code
  local -a args
  pane="$(ensure_pane "$name")"
  if [[ -n "$(pane_field "$name" agent)" ]]; then
    echo "실행 중: $name ($pane)"
    return 0
  fi
  herdr pane run "$pane" "cd $(printf '%q' "$ROOT") && clear" >/dev/null
  for _ in $(seq 1 15); do
    [[ "$(pane_field "$name" cwd)" == "$ROOT" ]] && break
    sleep 1
  done
  if [[ "$(pane_field "$name" cwd)" != "$ROOT" ]]; then
    echo "cwd 이동 실패: $name ($pane)" >&2
    return 1
  fi
  read -r -a args <<<"$(session_args "$name")"
  args+=(-n "$name" --append-system-prompt-file "$ROOT/roles/$name.md" --permission-mode auto)
  [[ "$name" == "$REMOTE_ROLE" ]] && args+=(--remote-control "$name")
  for _ in $(seq 1 10); do
    if out="$(herdr agent start "$name" --kind claude --pane "$pane" --timeout 60000 -- "${args[@]}" 2>&1)"; then
      echo "시작: $name ($pane)"
      return 0
    fi
    code="$(jq -r '.error.code // empty' <<<"$out" 2>/dev/null || true)"
    case "$code" in
      agent_not_ready|agent_name_taken)
        echo "확인 필요: $name ($pane) 화면의 신뢰/권한 대화상자에 응답해야 함"
        BLOCKED=1
        return 0 ;;
    esac
    sleep 2
  done
  echo "시작 실패: $name ($pane): $out" >&2
  return 1
}

FAILED=0
for r in "${ROLES[@]}"; do start_agent "$r" || FAILED=1; done

echo "workspace: $WS (blocked=$BLOCKED failed=$FAILED)"
exit "$FAILED"
