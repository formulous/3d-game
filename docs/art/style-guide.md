# 아트 스타일 가이드

## 방향
- 저다각형 + 면 단위 음영. 텍스처 없이 정점 색과 셰이더의 절차 무늬로 그림
- 덩어리는 틈 없이 이어진 층진 암벽(시안 012 C안, 결정 D1). 칸 경계는 옅은 선, 조준한 덩어리만 선이 밝아짐
- 광물 칸은 칸 전체가 광물이고 여섯 면에 그 광물의 형상이 돋아 있음. 색 없이 형상만으로 구분됨
- 어둠이 기본. 빛은 내 등불, 공동의 하늘빛, 수정, 심장석

## 규격
| 항목 | 값 |
|---|---|
| 단위 | 1 = 1m. 덩어리 1칸 = 1m |
| 덩어리 메시 | 원점 칸 중심, ±0.5m, 면당 4×4 격자(192 삼각형) + 형상. scale 1 |
| 굴곡 | 셰이더가 월드 위치로 계산. 최대 약 10cm(`_WarpAmp`) |
| 조각 | 실제 크기 6~14cm, 10~72 삼각형 |
| 도구 | 원점 = 손잡이. 164~508 삼각형 |
| 소품 | 원점 = 바닥 가운데. 130~864 삼각형 |
| 아이콘 | 256×256, 투명 배경, 모델을 Unity에서 렌더 |
| UI 스킨 | 48px 9조각, 테두리 16px, 모서리 깎임 |

## 셰이더
| 이름 | 용도 | 값 |
|---|---|---|
| `Game/RockLit` | 덩어리·조각 | `_Kind` 0 바위 1 금속 2 반투명 3 무광 4 발광 5 반점 / `_Grain` 0~6 암반 결 / `_Damage` 0~1 실금 / `_Aim` 0·1 조준 / `_LineStrength` 경계선 / `_WarpAmp` 굴곡 / `_Anchor` 떨어질 때 고정 |
| `Game/PropLit` | 도구·소품 | 정점 색 rgb = 색, a = 광택, uv.x = 금속, uv.y = 발광 |
| `Game/FxSoft` | 불꽃·먼지·후광 | `_Soft` 둥근 감쇠, `_Lit` 등불 받기, `_Boost`, 합성 방식 |
- 모두 `_Ug*` 전역 조명 값(`GrayboxLit`과 같음)을 받음

## 색
- 암반·광물 색은 `UgBalance.json`의 값을 그대로 씀(재질 생성기가 읽음)
- 도구 단계: 돌 회색 → 쇠 → 푸른 강철 → 금빛 → 빛나는 청록 수정. 손잡이 띠: 삼끈 → 빨강 → 파랑 → 보라 → 청록
- UI: 구릿빛 `#A87838`, 밝은 강조 `#E8B45A`, 글자 `#F2EEE6`, 보조 `#A09A90`, 좋음 `#7FD6C2`, 막힘 `#C8553D`, 바탕 `#0E0F13`
- 구역: 첫 굴 따뜻한 등불 / 울림 공동 차가운 하늘빛 / 수정 동공 청록·보라 / 심층 주황·붉은 안개

## 만드는 방법
| 대상 | 원본 | 명령 |
|---|---|---|
| 덩어리·조각 | `art-src/ore-rock/ore.js`(시안과 같은 코드) | `node art-src/ore-rock/export.mjs` → `ChunkArtBuilder.Build` |
| 도구·소품·장비 | `art-src/props/props.mjs` | `node art-src/props/props.mjs` → `PropArtBuilder.Build` |
| 아이콘·스킨·배경·이펙트 재질 | `game/Assets/Art/Editor/UiArtBuilder.cs` | `UiArtBuilder.Build` |
- 실행: `tools/unity.sh -quit -executeMethod Game.ArtTools.<이름> -logFile -`
- 미리보기: `ChunkArtBuilder.Preview`, `PropArtBuilder.Preview` (`-artOut <경로>`)
- 사용 방법: `docs/discussions/020-full-game-interfaces.md`(덩어리), `021-art-assets-usage.md`(도구·소품·UI·이펙트)

## 013 화면 품질 반영 (2026-12-21)
- 광물: 칸 하나를 그 광물의 형상 덩어리로 채움(상자 몸통 없음). 윤곽만으로 구분되는 것이 기준. 안쪽 막음 면으로 뒤 비침을 막음. 생성은 `art-src/ore-rock/export.mjs`의 `MASS`
- 암반: 셰이더가 드러난 면 값(`_Open`, +X=1 −X=2 +Y=4 −Y=8 +Z=16 −Z=32)을 받아 모서리를 17~42cm 깎음. 면은 보로노이 칸별 굴절 음영과 색조 변화. 무채색 회색 금지
- 경계선: 세기 0.2, 6m 안에서만 보임. 조준 강조는 유지
- 광맥 흔적: 점이 아니라 뭉쳐 돋은 작은 마름모 결정 몇 개
- 구역 룩: `Resources/Look/zones.json`(구역 id별 `post`, `light`). 값만 고치면 게임에 반영됨
- 빛기둥: `Fx/mat_shaft`(`Game/FxShaft`, 가산 혼합, 위아래·가장자리로 사라짐). 닿는 바닥은 빛웅덩이, 천장 구멍 둘레는 밝게
- 동굴 외벽: `Chunks/shell_<구역 id>`(`_Shell = 1`)
- 주변을 물들이는 빛: 전역 `_LookGlows[8]`, `_LookGlowColors[8]`, `_LookGlowCount`. 심장석과 `Props/crystal_warm|pink|violet`
- 구역 3 암반(결 7): 청록·남색·보라 패치 + 벽에 박힌 금·분홍·보라 발광 결정. 구역 4 암반(결 8): 주황 균열, 멀리서는 달아오른 얼룩. `mat_heartshell`은 균열 빛이 강함
- 확인 방법: `tools/smoke.sh --tour`, `--showcase`. 전후 캡처는 `docs/art/captures/013-*`

## P3 반영 (2026-12-21)
### 구역 룩 (`game/Assets/Art/Resources/Look/zones.json`)
- 첫 굴: 주황 갈색(황토~테라코타). 등불 가까이는 금빛, 먼 곳은 깊은 갈색과 푸른 그늘. 겨자 노랑으로 뜨면 안 됨
- 울림 공동: 청록 안개 + 따뜻한 빛기둥, 바닥 이끼
- 수정 동공: 차가운 남색 바탕에 청록·보라 굵은 광맥, 벽에 박힌 발광 결정, 큰 입체 결정 군집(정동)
- 심층: 거의 검은 현무암 + 굵은 용암 광맥·웅덩이, 위쪽 붉은 열기 안개, 불티
- 값이 빌드에 굳는 파일이라 바꾼 뒤에는 빌드해서 확인함

### 암반
- 굳은 암반: 가늘고 군데군데 끊긴 지층선. 검은 암반: 거의 검정. 검푸른 암반: 어두운 강철 파랑(원색 파랑 금지)
- 강한 벽·바닥(관문): 검은 자줏빛 각진 판 + 가는 보랏빛 발광 틈. 채도는 틈에만
- 금속 광물은 면별 명암, 옥은 면이 살아나는 보석 재질(`ChunkArtBuilder`의 looks)
- 광원(`_LookGlows`) 근처 균열 발광은 광맥 구역(결 7·8)과 검은 암반에서만 강하게, 일반 암반은 빛으로만 물듦

### 이펙트 레시피 (`game/Assets/Art/Resources/Fx/recipes.json`)
- 원칙: 시야를 가리지 않으면서 규모가 느껴지게. 섬광은 0.15초 안, 파편은 작게 많이, 카메라 앞은 `avoidCamera`
- 벽 돌파: 건너편 색 섬광 → 빛줄기 → 번짐, 0.5초 뒤에는 건너편 조망이 열려 있어야 함
- 최상위 `screen`(화면 노출), `spill`(주변 번짐) 키는 g-system·g-gameplay가 적용

### 소품 (`art-src/props/props.mjs`)
- 구역별 거점: `counter_first`(천막) / `counter` / `counter_crystal` / `counter_deep`, 등불 `lantern` / `lantern_crystal` / `lantern_deep`
- 결정 군집 받침은 주변 암반 밝기의 불규칙한 바위 조각(상자 금지)

### 확인 방법
- `tools/smoke.sh --tour`의 장면으로 확인함: 구역 조망(a~e), 이펙트 연속 프레임(f~j), 암반 굴(k), 거점(l), 발견 장소(m)
- 전후 캡처는 `docs/art/captures/`에 둠. 보고에는 본 장면과 못 본 장면을 나눠 적음

### 성능
- `RockLit` 화소 계산이 넓은 구역 비용의 대부분임. 덩어리별 값은 인스턴스 속성, 먼 화소에서는 세부 계산(돋을새김, 반짝임, 박힌 결정, 경계선)을 건너뜀
