#!/usr/bin/env bash
set -uo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
APP="$ROOT/build/mac/g-game.app"
OUT=""
MODE="smoke"
TIMEOUT=600

usage() {
  cat >&2 <<'USAGE'
사용법: tools/smoke.sh [--app <g-game.app>] [--out <폴더>] [--preview] [--timeout <초>] [-- 추가 인자...]
  화면 없이(-batchmode) 빌드를 실행하고 캡처를 RenderTexture로 찍어 PNG로 남김. 화면 잠금과 무관함
  기본: -ugSmoke 1단계 → 2단계(이어하기), 결과는 <폴더>/s1.log·s2.log·*.png
  --preview: UI 미리보기(-uiPreview) 캡처만
  --tour: 구역 조망(-ugTour). 첫 굴·울림 공동·수정 동공·심층 벽 가까이/멀리·조망, 심장석 방, 이펙트(치기·깨짐·튕김·줍기 각 0·1·2·3·5·8·12·18프레임, 60fps 고정 시간). 장면마다 도구 숨긴 -notool 판도 찍음. 이펙트 레시피(g-recipe-*), 실제 장약(h-charge-*), 수정 동공 넓은 조망(c-crystal-wide-*)·정동(c-crystal-geode-*), 실제 벽/바닥 돌파(i-breach-*-NN), 도구 계열별 실제 채굴 입력(j-swing-<계열>-NN), 암반 굴 조망(k-rock-<암반id>), 거점(l-base-<권역>-<id>), 발견 장소(m-find-<id>, m-find-open-<id>-NN)
  --oldsave: 옛 저장(봉투 형식 1, 내부 형식 1) 두 가지를 넣고 새 게임 시작·제목 안내를 확인
  --showcase: 광물 진열(-ugShowcase). 굴(개인 조명)·공동(빛기둥) 조명 아래 광물·암반 전 종류를 5개씩 가까이 찍음
  저장은 <폴더>/save.json을 씀(사용자 저장은 건드리지 않음). 소리는 자동으로 꺼짐
  종료 코드: 모두 PASS면 0
USAGE
  exit 2
}

extra=()
while [[ $# -gt 0 ]]; do
  case "$1" in
    --app) APP="$2"; shift 2 ;;
    --out) OUT="$2"; shift 2 ;;
    --preview) MODE="preview"; shift ;;
    --showcase) MODE="showcase"; shift ;;
    --tour) MODE="tour"; shift ;;
    --oldsave) MODE="oldsave"; shift ;;
    --timeout) TIMEOUT="$2"; shift 2 ;;
    --) shift; extra=("$@"); break ;;
    -h|--help) usage ;;
    *) usage ;;
  esac
done

BIN="$APP/Contents/MacOS/g-game"
[[ -x "$BIN" ]] || { echo "빌드 없음: $BIN" >&2; exit 2; }
[[ -n "$OUT" ]] || OUT="${TMPDIR:-/tmp}/g-game-smoke-$(date +%H%M%S)"
mkdir -p "$OUT"

run() {
  local log="$1"; shift
  "$BIN" -batchmode "$@" -savePath "$OUT/save.json" -logFile "$OUT/$log" ${extra[@]+"${extra[@]}"} >/dev/null 2>&1 &
  local pid=$!
  local waited=0
  while kill -0 "$pid" 2>/dev/null; do
    if (( waited >= TIMEOUT )); then
      kill "$pid" 2>/dev/null
      echo "[smoke] 시간 초과 ${TIMEOUT}s: $log" >&2
      return 1
    fi
    sleep 1
    waited=$((waited + 1))
  done
  wait "$pid"
}

if [[ "$MODE" == "preview" ]]; then
  run p.log -uiPreview -uiPreviewOut "$OUT"
  count=$(grep -c "captured offscreen ok" "$OUT/p.log" 2>/dev/null || echo 0)
  echo "[smoke] 미리보기 캡처 ${count}장: $OUT"
  [[ "$count" -gt 0 ]]
  exit $?
fi

if [[ "$MODE" == "oldsave" ]]; then
  rc=0
  printf '%s' '{"version":1,"kind":"ug","playSeconds":3600,"game":"{}","world":"","worldBytes":0,"seen":""}' > "$OUT/save.json"
  run old1.log -ugSmoke -ugSmokeStage old -ugSmokeOut "$OUT"
  grep -h "RESULT" "$OUT/old1.log" | tail -1 | grep -q PASS || rc=1
  printf '%s' '{"version":2,"kind":"ug","playSeconds":14011,"game":"{\"version\":1,\"money\":66946,\"bagTier\":5}","world":"","worldBytes":0,"seen":""}' > "$OUT/save.json"
  run old2.log -ugSmoke -ugSmokeStage old -ugSmokeOut "$OUT"
  grep -h "RESULT" "$OUT/old2.log" | tail -1 | grep -q PASS || rc=1
  grep -h "FAIL\|RESULT\|title notice" "$OUT/old1.log" "$OUT/old2.log"
  exit $rc
fi

if [[ "$MODE" == "tour" ]]; then
  run tour.log -ugTour -ugTourOut "$OUT"
  grep -h "\[UgTour\]" "$OUT/tour.log" | grep -v " ok$" | tail -20
  grep -q "\[UgTour\] done [1-9]" "$OUT/tour.log"
  exit $?
fi

if [[ "$MODE" == "showcase" ]]; then
  run show.log -ugShowcase -ugShowcaseOut "$OUT"
  grep -h "\[UgShowcase\]" "$OUT/show.log" | tail -1
  grep -q "\[UgShowcase\] done [1-9]" "$OUT/show.log"
  exit $?
fi

rm -f "$OUT/save.json"
run s1.log -ugSmoke -ugSmokeOut "$OUT"
r1="$(grep -h "RESULT" "$OUT/s1.log" 2>/dev/null | tail -1)"
run s2.log -ugSmoke -ugSmokeStage 2 -ugSmokeOut "$OUT"
r2="$(grep -h "RESULT" "$OUT/s2.log" 2>/dev/null | tail -1)"
grep -h "FAIL" "$OUT/s1.log" "$OUT/s2.log" 2>/dev/null
echo "[smoke] 1단계: ${r1:-결과 없음}"
echo "[smoke] 2단계: ${r2:-결과 없음}"
echo "[smoke] 출력: $OUT"
[[ "$r1" == *PASS* && "$r2" == *PASS* ]]
