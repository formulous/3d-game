#!/bin/bash
set -e
C="$1"
O="$2"
T="$C/tour"
M="$C/smoke"
D="$(cd "$(dirname "$0")" && pwd)"
node "$D/montage.mjs" "$O/final-overview-1.png" 5 "땅속 여정 — 시작 방에서 심장석까지" \
 "$M/01-start-room.png|시작 방" "$T/a-first-wall-far.png|첫 굴" "$M/04-strong-wall.png|강한 벽" "$T/i-breach-wall-12.png|돌파 순간" "$T/b-cavern-view-1.png|울림 공동" \
 "$T/c-crystal-wide-1.png|수정 동공" "$T/c-crystal-geode-2.png|정동" "$T/d-deep-view.png|심층" "$T/e-heart-stage-4.png|심장석" "$M/12a-ending.png|엔딩"
node "$D/montage.mjs" "$O/final-overview-2.png" 4 "성장과 화면 — 도구, 거점, 발견" \
 "$T/j-swing-pickaxe-05.png|곡괭이" "$T/j-swing-drill-12.png|드릴" "$T/j-swing-charge-30.png|발파 장약" "$M/10-shop.png|판매대" \
 "$M/08-map-cavern.png|지도" "$T/l-base-0-start.png|거점: 첫 굴" "$T/l-base-0-cavern1.png|거점: 울림 공동" "$T/l-base-1-crystal.png|거점: 수정 동공" \
 "$T/l-base-1-deep.png|거점: 심층" "$T/m-find-goldpocket.png|광물: 금맥 주머니" "$T/m-find-shaftvein.png|광물: 자수정 무리" "$T/m-find-gemroom-in.png|광물: 심층 보석 방"
