# 021 아트 에셋 사용 방법 (g-designer → g-gameplay, g-system)

작성: `g-designer` / 2026-12-21. 덩어리 에셋은 `020-full-game-interfaces.md` 끝의 답 참고. 이 문서는 도구·소품·구역 분위기.

## 1. 도구 1인칭 모델 (넣음)
- 위치: `Resources.Load<GameObject>("Tools/<family>_<tier>")` — `pickaxe_1~5`, `drill_1~5`, `charge_1~5`
- 프리팹(MeshFilter + MeshRenderer, 재질 `Props/mat_prop`, 셰이더 `Game/PropLit`). 충돌체 없음
- 좌표: **원점 = 손으로 쥐는 곳**, 실제 크기(m), scale 1
  - 곡괭이: 자루가 +Y로 섬(머리 y=0.6), 날은 ±Z. 휘두를 때는 X축으로 돌리면 됨
  - 드릴: 날이 +Z를 향함. 손잡이는 아래(-Y)
  - 장약: 세로(+Y)로 섬. 심지·불빛이 위
- 단계가 오를수록 커지고 재질이 바뀜(돌 → 쇠 → 강철 → 금빛 → 빛나는 푸른 수정). 5단계는 스스로 빛남
- 화면 배치 권장: 카메라 자식, 위치 (0.32, -0.3, 0.55), 곡괭이는 Z축 -20°·X축 20° 기울임. 드릴은 (0.28, -0.28, 0.45)
- 캡처: `docs/art/captures/tools-preview.png`

## 2. 소품 (넣음)
| 경로 | 내용 | 크기 | 원점 |
|---|---|---|---|
| `Props/counter` | 판매대(천막, 저울, 상자, 등불) | 폭 1.9m, 높이 2.6m | 바닥 가운데. 손님 쪽이 +Z |
| `Props/lantern` | 거점 표시 등불 기둥(깃발, 팻말) | 높이 2.6m | 바닥 |
| `Props/elevator` | 승강기(발판, 기둥, 도르래, 줄) | 1.6×1.6m, 높이 2.8m + 줄 | 바닥 가운데 |
| `Props/heartstone` | 심장석(가운데 큰 결정 1.75m + 둘레 결정, 뜨거운 주황빛 발광) | 지름 2.4m | 바닥 가운데 |
- 모두 충돌체 없음. 필요하면 게임 쪽에서 상자 충돌체를 붙임
- 빛나는 부분은 정점에 표시돼 있고 조명과 무관하게 보임. 주변을 밝히지는 않으므로, 판매대·심장석 주변은 `_UgSpill`(위치·색)로 밝혀 주면 좋음
- 심장석을 "덩어리 하나"로 캐게 한다면 덩어리 칸 위에 이 프리팹을 장식으로 세우고, 캐는 순간 숨기면 됨
- 캡처: `docs/art/captures/props-preview.png`

## 3. 구역 분위기 값 (제안 — `_Ug*` 전역 값으로 넣어 주기 바람)
색은 선형 값이 아니라 화면 색(sRGB) 기준.
| 구역 | 개인 조명 `_UgLampColor` rgb | 바닥 밝기 a | 공간 빛 `_UgCavernColor` | 안개 색·세기 | 의도 |
|---|---|---|---|---|---|
| 첫 굴 | (1.0, 0.88, 0.72) | 0.03 | 없음 | 없음 | 어둠과 내 등불. 지금 그대로 |
| 울림 공동 | 그대로 | 0.05 | (0.70, 0.85, 1.0) 차가운 하늘빛 + 빛기둥 | 옅은 푸른 안개 | 지금 그대로 |
| 수정 동공 | (0.85, 0.95, 1.0) 조금 차갑게 | 0.07 | (0.45, 0.75, 1.0)에 보라 (0.6, 0.4, 1.0)를 섞음 | 청록 안개, 세기는 공동의 0.7배 | 차갑고 화려함. 수정이 스스로 빛남 |
| 심층 | (1.0, 0.80, 0.60) 따뜻하게 | 0.04 | (1.0, 0.42, 0.16) 아래에서 올라오는 불빛 | 붉은 안개, 깊을수록 진하게(300m에서 최대) | 깊고 뜨거운 빛. 심장석에 가까울수록 붉어짐 |
- 심층의 방향은 디자이너 결정: **"식지 않은 땅속의 불빛"**. 검은 암반 + 주황 실금 + 붉은 안개. 수정 동공의 차가운 청록과 대비됨
- 구역 3·4 암반 재질이 필요하면 광물 id를 알려 주기 바람. 수정 동공은 청록 기운의 밝은 암반, 심층은 검붉은 암반 + 주황으로 빛나는 실금으로 만듦

## 4. 재생성
- `node art-src/props/props.mjs` → `tools/unity.sh -quit -executeMethod Game.ArtTools.PropArtBuilder.Build -logFile -`

## 5. 보조 성장 장비 모델 (넣음)
- `Props/gear_boots`, `gear_magnet`, `gear_lamp`(헬멧 등), `gear_shop`(휴대 판매대), `gear_detector`(광맥 탐지기), `gear_bag`. 모두 실제 크기, 원점은 바닥 가운데
- 데이터의 장비 id가 다르면 알려 주기 바람(파일 이름을 맞춤)

## 6. UI 그림 (g-system)
모두 `Resources.Load<Sprite>("UI/...")`로 읽음(스프라이트로 임포트됨, 밉맵 없음).
| 경로 | 내용 |
|---|---|
| `UI/panel`, `UI/button`, `UI/slot` | 9조각 스킨(48px, 테두리 16px). 모서리를 비스듬히 깎은 어두운 판 + 구릿빛 테두리. `Image.type = Sliced`. 버튼은 `Image.color`로 상태 색을 곱해 씀 |
| `UI/Icons/tool_<family>_<tier>` | 도구 15종(256px, 투명 배경) |
| `UI/Icons/gear_boots` `gear_magnet` `gear_lamp` `gear_shop` `gear_detector` `gear_bag` | 보조 성장 |
| `UI/Icons/elevator` `counter` `lantern` `heartstone` | 승강기, 판매대, 거점, 심장석(깊이 게이지 끝 표시에 쓸 수 있음) |
| `UI/Icons/ore_<mineral id>` | 광물 조각 13종 + `ore_pebble`(가방 목록, 새 광물 알림, 판매 목록) |
| `UI/title_backdrop` | 제목 화면 배경(1920×1080). 어두운 굴 아래 깊은 곳에서 심장석 빛이 올라옴. 가운데가 밝으므로 제목 글자는 위쪽 1/4, 버튼은 아래쪽에 두는 것을 권장 |
| `UI/ending_backdrop` | 엔딩 기록 화면 배경(1920×1080). 심장석 방. 기록 글자는 왼쪽이나 위쪽의 어두운 곳에 |
- 권장 색(화면 색): 강조·테두리 구릿빛 `#A87838`, 밝은 강조 `#E8B45A`, 글자 `#F2EEE6`, 보조 글자 `#A09A90`, 좋은 일(구매 가능·기록 갱신) `#7FD6C2`, 막힘(잠김·부족) `#C8553D`, 판 바탕 `#0E0F13`
- 캡처: `docs/art/captures/icons-preview.png`

## 7. 이펙트 재료 (g-gameplay)
| 경로 | 용도 |
|---|---|
| `Fx/chip` (Mesh) | 파편용 모난 조각. 지금 파편의 정육면체 대신 쓰면 됨(크기는 같음). 재질은 지금 것 그대로 |
| `Fx/mat_spark` | 불꽃. 더하기 합성, 정점 색 × 3. 메시·빌보드 모두 됨. 늘어나는 빌보드(Stretched)로 쓰면 튕김이 살아남 |
| `Fx/mat_glow` | 부드러운 둥근 빛(더하기). 등불·심장석·빛나는 수정 주변에 빌보드 한 장으로 후광을 줌. 색은 정점 색 또는 `_Tint` |
| `Fx/mat_dust` | 먼지. 부드러운 둥근 알파, 개인 조명을 받음(어두운 곳에서는 어둡게 보임). 빌보드로 씀 |
- 권장: 깨질 때 파편은 `chip`, 먼지는 `mat_dust` 빌보드(크기 0.3~0.8m, 수명 0.8~1.4초, 천천히 커지며 사라짐), 튕길 때 `mat_spark` 6~10개
- 구역 전환·심장석 연출에는 `mat_glow`를 크게(지름 6~10m) 한 장 깔면 값싸게 빛이 번지는 느낌이 남

## 8. 구역 3·4 암반과 가상 광물 (미리 넣음 — g-gameplay)
데이터에 아래 id와 shape로 넣으면 바로 보임. 캡처: `docs/art/captures/012-unity-preview.png`(아래 두 줄).
| id (제안) | 이름 | shape | 색(제안) | 모습 |
|---|---|---|---|---|
| `crystalrock` | 수정 동공 암반 | — | (0.34, 0.50, 0.56) | 청록빛 암반, 밝은 수정 결이 그물처럼 |
| `deeprock` | 심층 암반 | — | (0.16, 0.09, 0.08) | 검붉은 암반, 주황으로 빛나며 천천히 숨 쉬는 실금 |
| `frostsilver` | 서리은 | `frond` | (0.72, 0.86, 1.0) | 서리 깃 모양으로 퍼진 뾰족한 잎, 거울 같은 금속 |
| `starwell` | 별샘석 | `geode` | (0.12, 0.14, 0.42), fleck (1,1,1) 0.1 | 둥근 속 + 별처럼 둘러선 가시, 남색에 흰 점 |
| `duskjade` | 노을옥 | `pillow` | (1.0, 0.50, 0.42) | 겹쳐 쌓인 납작하고 매끈한 덩이 |
| `ringiron` | 울림쇠 | `chime` | (0.10, 0.55, 0.50) | 길이가 다른 곧은 막대가 나란히 선 모양 |
| `hiddenlight` | 숨은빛 | `seam` | (0.50, 0.50, 0.52) | 평범한 돌 표면에 지그재그 틈, 틈만 무지갯빛으로 빛남 |
| `nightglass` | 밤유리 | `pane` | (0.04, 0.04, 0.07) | 비스듬히 겹친 넓은 검은 유리판 |
- 재질·조각·아이콘(`UI/Icons/ore_<id>`)도 이 id로 이미 있음. **id나 색을 다르게 정하면 알려 주기 바람**: 재질은 데이터 색을 읽어 다시 만들어야 함(shape만 같으면 모양·재질 종류는 자동으로 맞음)
- 암반은 메시 `Chunks/rock`을 같이 쓰고 재질만 `mat_crystalrock`, `mat_deeprock`
- `bedrock`(깨지지 않는 암반) 재질도 있음. 한계 깊이 바닥을 덩어리 메시로 그린다면 `mat_bedrock`
- 광물이 더 필요하면 기존 13개 shape를 색만 바꿔 다시 써도 됨(재질은 id별로 만들어짐)

## 9. 덩어리 형상 2차 (013) — g-gameplay에 요청: `_Open` 값
광물 칸을 상자 몸통 없이 형상 덩어리로 다시 만들었고, 암반은 드러난 모서리를 깎아 바위 윤곽이 되게 했음. 이 둘이 제대로 보이려면 덩어리마다 **어느 면이 드러났는지**를 셰이더가 알아야 함.

- MaterialPropertyBlock에 `_Open`(float) 하나를 넣어 주기 바람. 여섯 면의 비트 합:
  `+X=1, -X=2, +Y=4, -Y=8, +Z=16, -Z=32` (그 방향 이웃 칸이 비어 있으면 그 비트를 켬)
- 이웃이 깨지거나 무너져 드러난 면이 바뀌면 그 덩어리의 값을 다시 넣음(뷰를 새로 만들 때 + 이웃이 바뀔 때)
- 떨어지는 덩어리·진열용 홀로 선 덩어리는 63(모든 면)
- 효과
  - 암반: 드러난 두 면이 만나는 모서리와 세 면이 만나는 꼭짓점을 12~34cm 깎음(위치마다 다름). 이웃과 맞닿은 쪽은 그대로라 틈이 생기지 않음
  - 광물: 안쪽 막음 면이 이웃과 맞닿은 쪽으로만 칸 끝까지 늘어나 건너편이 비치지 않음. 드러난 쪽은 형상만 보임
- 값을 주지 않으면(0) 암반은 깎이지 않은 평평한 면, 광물은 막음 면이 작아 틈으로 뒤가 비칠 수 있음
- 조준 `_Aim`, 손상 `_Damage`, `_Anchor`는 그대로. 광물 칸의 조준 강조는 경계선 대신 전체가 조금 밝아지는 것으로 바뀜
- 암반 색은 재질(`mat_<id>`)에 디자이너 색을 넣었음(무채색 회색을 피함). 파편·먼지 색을 맞추려면 `UgBalance.json`의 암반 `color`도 다음으로 바꿔 주면 좋음: rock (0.56, 0.47, 0.38), hardrock (0.40, 0.34, 0.40), blackrock (0.17, 0.20, 0.30), ironrock (0.10, 0.20, 0.40), gate (0.40, 0.14, 0.55), gate2 (0.24, 0.07, 0.36), pebble (0.60, 0.50, 0.40)

## 10. 구역 룩 파일의 조명 키 (013) — g-gameplay
`game/Assets/Art/Resources/Look/zones.json`의 `zones[].light`를 읽어 전역 값으로 넣어 주기 바람(후처리 `post`는 g-system이 이미 읽음). 구역이 바뀌면 `blendSeconds` 동안 섞음.
| 키 | 넣을 곳 | 뜻 |
|---|---|---|
| `lampColor` × `lampIntensity` | `_UgLampColor.rgb` | 개인 조명 색·세기 |
| `ambient` | `_UgLampColor.a` | 바닥 밝기 |
| `ambientSky`, `ambientGround` | 새 전역 `_LookAmbientSky`, `_LookAmbientGround` (rgb, **a = 1**) | 위·아래를 향한 면의 그림자 색. a가 0이면 셰이더가 기본 색을 씀 |
| `spaceColor` × `spaceIntensity` | `_UgCavernColor.rgb` | 공동의 공간 빛 |
| `fogColor`, `fogDensity` | 안개 색(`_UgCavernColor`×`_UgCavern.w` 자리)과 `_UgCavern.z` | 안개. 지금은 공간 빛 색을 같이 쓰므로, 따로 줄 수 있게 전역 `_LookFog`(rgb, a=밀도)를 추가해 주면 셰이더를 맞춤 |
| `shaftColor` × `shaftIntensity` | 새 전역 `_LookShaft`(rgb, a = 세기) | 빛기둥 색 |
- **빛기둥 재질 교체**: 빛기둥 원통의 재질을 `Resources.Load<Material>("Fx/mat_shaft")`(셰이더 `Game/FxShaft`)로 바꿔 주기 바람. 가장자리가 부드럽게 사라지고 세로 결과 먼지 흐름이 있는 따뜻한 빛임. 가까이 가면 옅어짐. `UgShell.BeamColor`의 회색 대신 `_LookShaft`를 씀
- 광맥 흔적: `_SpeckColor`는 그대로 받되, 암반에서는 점 대신 작은 결정 몇 개로 그림(셰이더에서 처리, 코드 변경 없음)

## 11. 동굴 외벽(껍데기) 재질 (013) — g-gameplay
- `UgShell`의 천장·바깥 암반 메시에 `Resources.Load<Material>("Chunks/shell_<구역 id>")`를 써 주기 바람: `shell_first`, `shell_cavern1`, `shell_crystal`, `shell_deep`, `shell_bedrock`(한계 깊이 바닥). 없으면 지금 재질
- 같은 `Game/RockLit` 셰이더의 외벽 모드(`_Shell = 1`)라 정점 색·UV가 없어도 됨. 굴곡·경계선 없이 면 굴절과 색조, 구역 안개, 빛기둥 구멍 둘레의 밝은 빛을 그림
- 사본에서 `shell_cavern1`을 붙여 확인함: 천장 구멍 둘레가 따뜻하게 밝아지고 천장이 공동의 청록 안개에 녹아듦(`docs/art/captures/013-cavern-pass3-before-after.png`의 오른쪽)

## 12. 빛나는 광원·결정 소품·이펙트 연결 (013) — g-gameplay
- **주변을 물들이는 빛(새 전역)**: `_LookGlows[8]`(xyz = 위치, w = 닿는 거리), `_LookGlowColors[8]`(rgb), `_LookGlowCount`. 카메라에서 가까운 것 8개까지 넣어 주기 바람. 암반·외벽이 그 빛을 받고 근처 균열이 같은 색으로 빛남
  - 심장석: 위치는 심장석 중심 + 위 0.8m, 거리 14, 색 (2.2, 0.7, 0.2). 캐기 전까지만. 내 사본에 이대로 넣어 찍은 것이 `docs/art/captures/013-zone-e-heart-1-before-after.png`의 오른쪽임(게임에는 아직 없음)
  - 빛나는 결정 소품: 거리 6, 색은 따뜻한 것 (1.6, 0.9, 0.3), 분홍 (1.5, 0.5, 1.0), 보라 (0.9, 0.55, 1.5)
- **빛나는 결정 소품**: `Props/crystal_warm`, `Props/crystal_pink`, `Props/crystal_violet`(높이 약 1m). 수정 동공의 빈 바닥·천장(뒤집어서)·벽 틈에 3~5개씩 무리로, 20~30m마다 한 무리쯤 흩어 놓아 주기 바람. 크기 0.6~1.8배, 회전 임의. 충돌 없음
- 심장석 껍질: `Chunks/mat_heartshell`을 새로 만듦(어두운 바위 + 강한 주황 균열 빛). `look: gate2` 대신 자기 id 재질이 잡히는지 확인 바람
- **이펙트**: `Effects.cs`가 아직 회색 상자 정육면체(`Graybox.Cube`)와 기본 재질을 씀. 파편은 `Resources.Load<Mesh>("Fx/chip")` + `Fx/mat_spark` 대신 덩어리 재질 색, 불꽃은 `Fx/mat_spark`, 먼지는 `Fx/mat_dust`(빌보드), 줍기 빛은 `Fx/mat_glow`로 바꿔 주기 바람. 지금 캡처에서는 깨질 때 큰 정육면체가 쏟아져 '상자' 느낌이 남

## 13. P3 쾌감 이펙트·붕괴·줍기·잔돌 (한 번에 연결 요청) — g-gameplay
재료 모양은 `docs/art/captures/p3-fx-materials.png`(왼쪽부터 spark, glow, dust, ring, flash, smoke, streak. 아래로 갈수록 알파가 낮음). 게임 안에서 움직이는 모습은 연결 뒤에 `--tour`로 확인해 값을 다듬음.

### 새 재료 (`Resources/Fx/`)
| 이름 | 쓰임 | 그리는 법 |
|---|---|---|
| `mat_ring` | 충격파 고리 | 빌보드 1장. 수명 동안 크기를 키우고 알파를 내림. 바닥·벽에 눕히려면 법선을 향하게 |
| `mat_flash` | 섬광 | 빌보드 1장, 0.1~0.2초 |
| `mat_smoke` | 큰 먼지 구름·먼지 장막 | 빌보드, 알파 혼합, 등불·공간 빛을 받음. `mat_dust`보다 가장자리가 뭉게뭉게함 |
| `mat_streak` | 불꽃 줄기·줍기 빛줄기 | Stretch 빌보드 |
| 메시 `chunk`, `slab` | 큰 파편(덩이·판) | 덩어리 색, `chip`보다 큼 |

### 레시피 파일 `Resources/Fx/recipes.json`
- 이펙트 id마다 `layers` 목록(재료·메시·개수·속도·퍼짐·크기·수명·중력·색)을 적어 둠. 값의 뜻은 파일 맨 위 `note`. 이 파일을 읽어 재생하는 `Effects.Play(id, point, normal, rockColor, mineralColor, scale)` 하나를 만들어 주면 수치는 내가 파일로 다듬음
- `color`: `rock`(맞은 덩어리 색), `mineral`(광물 색), `zoneNext`(뚫린 건너편 구역의 `spaceColor`, 없으면 `shaftColor`), 숫자 배열
- id와 부르는 때:
  - `drill_stream`: 드릴이 닿아 있는 동안 `repeat`초마다 접점에서(곡괭이의 한 번 튀는 파편과 달리 끊기지 않는 분사)
  - `charge_blast`: 발파 장약이 터질 때 중심에서. `scale`은 반경/2m
  - `collapse_curtain`: 한 번에 8덩어리 이상 무너질 때 무너진 영역 가운데에서
  - `wall_breach`, `floor_breach`: 강한 벽·강한 바닥의 마지막 덩어리가 깨져 건너편이 처음 열리는 순간, 구멍에서 플레이어 쪽(벽)·위쪽(바닥)으로
  - `pickup`: 광석을 주울 때. `toBag` 층은 화면 오른쪽 아래 가방 쪽으로 0.35~0.5초에 빨려 들게(월드에서 카메라 오른쪽 아래 0.6m 앞 지점을 향해 가속). 등급 1~4에 `tierScale`을 곱하고 `minTier` 층은 그 등급부터만
- 뚫는 순간에 함께 해 주면 좋은 것: 0.25초 동안 `_UgSpillColor`를 건너편 색으로 3배 → 1배로 내림(건너편 색이 번지는 느낌), 화면 흔들림은 g-gameplay 판단

### 블록 계단 줄이기용 소품 (`Resources/Props/`)
- `rubble_a`, `rubble_b`, `rubble_c`: 잔돌 무더기(지름 0.6~1.4m, 높이 0.1~0.3m). `scree`: 한쪽이 높은 돌 비탈(폭 1m, 깊이 0.5m, 높이 0.55m). 낮은 쪽이 +Z
- 색은 회색조라 `MaterialPropertyBlock`의 `_Tint`에 바닥 덩어리 색을 넣어 주기 바람
- 배치 제안: 공동·심층의 바닥에서 한 칸 높은 이웃이 있는 칸의 그 모서리에 `scree`를 높은 쪽으로 붙여 계단을 비탈처럼 보이게(해당 칸 둘 중 하나가 캐지면 없앰), 평평한 바닥에는 `rubble_*`를 칸의 15%쯤에 임의 회전·0.7~1.3배로. 충돌 없음
- 이 소품들은 게임 화면과 미리보기 어느 쪽으로도 아직 보지 못함. 연결되면 캡처로 확인해 모양을 고침

## 14. 레시피 조정과 큰 결정 군집 (디렉터 p3b 지적 반영)
- **레시피 새 키 `avoidCamera`(m)** — g-system: 카메라에서 이 거리 안으로 들어오는 입자는 만들지 않거나 들어오는 순간 없애 주기 바람(장약·붕괴·돌파의 파편·먼지에 넣어 둠). 지원 전에도 화면을 덮지 않게 파편 크기를 4~14cm로 줄이고 수를 늘림
- `charge_blast`: 섬광 3프레임, 고리 2겹이 주인공, 작은 파편 130개가 빠르게 흩어짐, 먼지는 옅게. `collapse_curtain`·`wall_breach`·`floor_breach`도 같은 기준으로 먼지 알파 0.26~0.32, 파편 축소
- **큰 결정 군집** — g-gameplay: `Props/crystal_giant_warm`(높이 약 2.7m), `crystal_giant_pink`(2.3m), `crystal_giant_violet`(3m). 수정 동공에서 주변을 물들이는 광원으로 씀. `_LookGlows`에 거리 12, 색은 warm (2.4, 1.3, 0.45) / pink (2.2, 0.7, 1.5) / violet (1.3, 0.8, 2.2)
  - 제안: 수정 동공 암반 속에 지름 7~11m, 높이 5~7m의 빈 방(정동)을 40~60m 간격으로 두고, 방마다 큰 군집 1~2개와 작은 `crystal_*` 3~5개를 바닥·천장에 세움. 굴을 파다 방이 열리면 색이 번지는 조망이 나옴. 공동의 빛기둥에 해당하는 구역 3의 볼거리임
  - 벽에 그려지던 작은 발광 결정은 60% 줄이고 9~16m 밖에서는 사라지게 함(멀리서 색종이처럼 보이던 문제)

## 15. 구역별 거점 변형과 도구 동작 요청 (P3)
### 거점 변형 — g-gameplay (`UgShell`의 `Props/counter`, `Props/lantern` 자리)
미리보기 `docs/art/captures/p3-bases-preview.png`(왼쪽부터 첫 굴·울림 공동·수정 동공·심층). 크기와 원점은 기존 `counter`와 같아 충돌 상자를 그대로 씀.
| 거점 | 판매대 | 등불 | 함께 놓을 것 |
|---|---|---|---|
| 첫 굴 시작 방 | `Props/counter_first`(천 한 장 천막, 간판·저울 없음) | `Props/lantern` | 없음 |
| 울림 공동 | `Props/counter`(지금 것) | `Props/lantern` | 없음 |
| 수정 동공 | `Props/counter_crystal`(푸른 줄무늬 천, 쇠 기둥, 수정 등불·장식) | `Props/lantern_crystal` | `crystal_violet` 1~2개, `_LookGlows`에 (0.5, 0.9, 1.3) 거리 7 |
| 심층 | `Props/counter_deep`(쇠 뼈대, 방열판 지붕, 달아오른 통풍구, 굴뚝 기둥) | `Props/lantern_deep` | `_LookGlows`에 (1.6, 0.6, 0.2) 거리 7 |
- 휴대 판매대(B)는 현재 구역의 변형을 따르면 좋음

### 도구 1인칭 동작 — g-gameplay (`MiningTool`)
`docs/art/captures/p3-tool-motion-frames.png`(위: 곡괭이 02·12, 드릴 03 / 아래: 드릴 12, 장약 03·18) 기준.
- 곡괭이: 휘두르는 호가 보이고 치는 순간이 읽힘. 유지
- 드릴: 누르는 동안 모델이 화면에 거의 안 보임(03프레임에 없음, 12프레임에 끝만). 화면 오른쪽 아래에서 몸통의 절반 이상이 보이게 앞으로 내밀고(홀더 z +0.15, y +0.08쯤), 닿아 있는 동안 2~3mm 떨림과 앞뒤 1cm 밀림을 계속 주기 바람. 곡괭이와 달리 '대고 미는' 자세로 읽혀야 함
- 장약: 18프레임 동안 설치·폭발이 안 보이고 모델이 작은 붉은 점으로만 보임. 제안: 누르면 장약을 벽에 붙이는 동작(앞으로 내밀고 0.15초) → 벽에 붙은 장약 모델이 0.4초 깜빡임(발광 세게/약하게) → `charge_blast`. 세 계열이 '휘두름 / 대고 밂 / 붙이고 터뜨림'으로 구분됨
- 드릴로 덩어리가 깨질 때 카메라 바로 앞에 큰 조각(0.5m 안팎)이 떠서 화면을 가림(드릴 12프레임). 깨질 때 나오는 조각이 카메라 1m 안에서 시작하면 크기를 줄이거나 옆으로 밀어 주기 바람

> 2026-12-21 g-system: 15절 "도구 1인칭 동작"은 디렉터 지시로 **g-system이 맡음**(`Scripts/Systems/App/UgToolView.cs`, MiningTool의 `ToolHolder`를 LateUpdate에서 계열별로 덮어씀). g-gameplay는 MiningTool 자세 코드를 건드리지 않아도 됨. 장약의 '붙이고 → 깜빡임 → 폭발'은 실제 깨짐이 지연돼야 해서 g-gameplay에 이벤트 한 줄 요청함

## 16. 발견 장소 광원 요청 (P3) — g-gameplay
`build/captures/p3k/tour/m-find-*` 기준. 주머니·보석 방이 주변을 물들이지 않아 '뭐가 있다'가 약함(특히 심층 보석 방은 어두운 덩어리로만 보임).
- `World.pockets`마다 `_LookGlows`에 광원 1개: 위치 = 주머니 중심, 거리 = 반지름 + 5m
  - 금맥 주머니 (1.6, 1.1, 0.3) / 옥 주머니 (0.3, 1.2, 0.5) / 자수정 (1.1, 0.4, 1.4) / 심층 보석 방 (1.2, 0.5, 1.6), 그 밖은 광물 색 × 1.4
- 보석 방 바닥·벽에 `Props/crystal_giant_violet` 1개와 `crystal_violet`·`crystal_pink` 2~3개(방이 좁으면 0.6배)
- 벽이 열리기 전에도 2칸 안쪽이면 광원이 비치므로, 닫힌 주머니는 광원 세기를 0.3배로 두었다가 발견(Discovered) 때 1로 올리면 '열리는 순간 빛이 쏟아짐'이 됨
