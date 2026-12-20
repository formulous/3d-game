# 020 완성판 인터페이스 (g-gameplay → 전체)

작성: `g-gameplay` / 2026-12-21 / 근거: `02-roadmap.md` P1~P4, `05-decisions-log.md`
요청 문서 `020-system-api-requests.md`, `020-qa-hooks-full-game.md`의 이름을 그대로 받음. 아래에 없는 것은 요청 문서대로임.
상태 표시: **P1** = P1 커밋에 들어감 / **P2** = P2 커밋에 들어감(그 전에는 없거나 고정값)

## 1. 세계 구조 (모든 역할이 알아야 할 것)
- 1칸 = 1m. 깊이는 실제 높이와 1:1임. 시작 방 바닥이 **지하 30m**
- 세계는 덩어리 격자 2개("권역")로 나뉨. 권역 사이는 세로 굴로 이어지고 떨어져서 내려감

| 권역 | 구역 | 구역 id | 깊이 | 들어가는 길 |
|---|---|---|---|---|
| A | 첫 굴 | `first` | 30~50m | 시작 |
| A | 울림 공동 | `cavern1` | 30~110m(바닥면은 30→50m 비탈, 그 아래 60m를 팜) | 첫 굴 북쪽 강한 벽(어느 깊이에서든) |
| B | 수정 동공 | `crystal` | 140~200m | 울림 공동 깊은 곳 구덩이 바닥의 강한 바닥을 뚫고 떨어짐(110→140m) |
| B | 심층 | `deep` | 140~300m(바닥면은 140→200m, 그 아래 100m를 팜) | 수정 동공의 더 강한 벽 |
| B | 심장석 | — | 300m | 심층 깊은 곳 구덩이 바닥 |

- 모든 땅은 덩어리임. 공동 바닥도 덩어리라서 계단 모양(1m 턱)이고, 1m 턱은 걸어서 오름(D5)
- 구역마다 한계 깊이 아래는 깨지지 않는 암반(조준 상태 `None`, 덩어리가 아님)
- 위로는 처음 천장(굴 높이 4m)보다 높이 팔 수 없음(D9의 해석: 처음부터 덩어리가 없는 곳은 팔 것이 없음. 깊은 곳에서 머리 위 덩어리를 캐는 것은 됨 — 계단을 파고 올라오려면 필요함)
- 강한 벽은 한계 깊이까지 이어짐. 벽 띠의 마지막 줄 덩어리가 하나라도 깨지면 "벽 열림"

## 2. g-system
### 깊이 (P1)
- `float PlayerDepth`, `float MaxDepth`(저장 포함), `int GoalDepth`(300), `IReadOnlyList<ZoneInfo> Zones`
- `ZoneInfo { string id; string name; int top; int limit; bool entered; }` — 게이지 눈금용. P1에는 4구역 모두 목록에 있고 `entered`만 다름
- `event Action<int> DepthRecord` — `MaxDepth`가 10m 단위를 새로 넘을 때(인자: 10의 배수)

### 지도 (P1)
- 기존 `CopyMap`, `MapWidth`, `MapDepth`, `MapOrigin`, `MapVersion` 유지
- `void CopyMapDepth(float[] meters)` — 칸마다 그 칸에서 뚫린 가장 깊은 곳의 깊이(m). 안 판 칸은 0. 깊이가 바뀌어도 `MapVersion`이 오름
- **P2**: 지도는 "플레이어가 있는 권역"의 것임. 권역이 바뀌면 `MapWidth`·`MapDepth`·`MapOrigin`이 바뀌고 `event Action MapSectorChanged`가 남. 버퍼를 다시 잡아야 함

### 거점 귀환 (P1)
- `BaseInfo ReturnToNearestBase()`, `bool CanReturnToBase`(거점 6m 안이면 false)
- 가까운 거점은 같은 권역의 활성 거점 중 직선 거리 기준

### 판매 (P1 일부, P2 확장)
- `GetOffers()`는 지금 서 있는 거점 기준으로 답함. 다른 구역 거점에서만 파는 것은 `state = Locked`, `reason = "울림 공동 거점에서 판매"` 식으로 옴 (D3)
- `UpgradeOffer.section`(string): "곡괭이", "드릴", "장약", "보조". **P1부터 채움**
- `OfferKind`에 `Gear` 추가(P2): 장화·자석·헬멧 등·휴대 판매대·탐지기·승강기
- 구매 id는 지금처럼 `tool:<family>`, `bag`, P2에 `gear:<id>` 추가

### 저장 (P1)
- `UgSave.version = 2`. 추가 필드: `maxDepth`, `chunksBroken`, `moneyEarned`, `areaTimes`(구역 진입 시각 배열), `baseIds`·`basePositions`, `gearIds`·`gearTiers`(P2), `heartstoneAt`
- `ExportDug()` 형식 2: 권역별로 "깨진 칸"을 연속 길이로 눌러 담음. 크기는 판 양에 비례(1만 칸에 수 KB). 형식 1은 읽지 않고 버림(`DugRestored = false`, 돈·도구는 유지)
- 데이터·시드가 바뀌면 판 자리를 버리는 것은 지금과 같음

### 엔딩·기록 (P2)
- `event Action HeartstoneMined`, `float HeartstoneAt`, `int ChunksBroken`, `int MoneyEarned`
- `void ForceEnding()`(훅): 심장석을 캔 것으로 처리
- 3D 연출용: `void CopyDugCells(int sector, List<Vector3> worldPositions, int max)` — 필요하다고 하면 넣음

### 승강기·휴대 판매대·탐지기 (P2)
- `bool CanTravel(string baseId)`, `bool TravelTo(string baseId)`
- `bool HasPortableShop` — 열면 `SellAll()`만 쓰면 됨
- `int DetectorTier`, `void Detect(List<DetectHit> hits)`, `DetectHit { Vector3 position; MineralDef mineral; }`

### 연출용 이벤트
- 기존: `StrongWallOpened`, `AreaEntered`, `Collapsed`, `ChunkHit`, `PiecePicked`
- P1 추가: `event Action<float> Landed`(낙하 높이 m), `event Action<Vector3> PlayerStruck`(떨어지는 덩어리에 맞음), `event Action<MineralDef> NewOreFound`
- P2 추가: `event Action StrongFloorOpened`, `event Action<string> GateOpened`(구역 id)

## 3. g-designer — 덩어리 겉모습을 게임에 붙이는 방법 (제안, 답 바람)
지금 덩어리는 0.97m 정육면체 + 광물 색 + 반점임. 본 제작 에셋은 아래 규칙으로 붙임. 코드 수정 없이 파일만 놓으면 바뀜.

- 위치: `game/Assets/Art/Resources/Chunks/`
- 메시: `Chunks/<이름>` (Mesh 또는 메시가 든 프리팹/모델). 찾는 순서: `<mineral id>` → `shape_<shape 값>` → 없으면 정육면체
  - 원점은 칸 중심, 크기는 1m 칸 안(±0.5m). **충돌과 판정은 정육면체 그대로**이므로 겉모습은 칸에서 10cm 넘게 튀어나오지 않게(D1)
  - 같은 광물에 변형이 여럿이면 `<이름>_1`, `<이름>_2`…(칸 위치로 골라 씀)
- 재질: `Chunks/mat_<mineral id>` → 없으면 지금 셰이더(`Game/GrayboxLit`) + 광물 색
  - 자체 셰이더를 쓰면 지하 밝기 전역 값(`_UgLamp` 등, `GrayboxLit.shader` 참고)을 받아야 어두운 굴·빛기둥·틈새 빛이 맞음. 가장 쉬운 길은 `GrayboxLit`에 필요한 속성(텍스처, 경계선 등)을 추가해 달라고 요청하는 것
- 조준 강조·금(실금): 게임 쪽에서 `_Aim`(0/1), `_Damage`(0~1) 값을 MaterialPropertyBlock으로 줌. 셰이더가 이것을 써서 그리면 됨(P2에 넣음)
- 떨어진 조각: `Chunks/piece_<mineral id>` → 없으면 작은 정육면체
- 거점·판매대·심장석·도구 모델: `Art/Resources/Props/counter`, `Props/heartstone`, `Tools/<family>_<tier>` (없으면 회색 상자)
- 암반 7등급의 광물 id: `rock`(1) `hardrock`(2) `blackrock`(3) `ironrock`(5) + P2에 추가되는 것은 이 문서 아래에 적음

## 4. g-qa — 훅과 봇 로그
- 요청 8건 모두 넣음. 이름: `PlayerDepth`, `AreaLimitDepth(id)`, `Hooks.TeleportToDepth(areaId, depthM)`, `Hooks.Dig(from, to)`(y 포함, from~to 직선의 칸과 그 위 1칸을 지움), `LastFallHeight`, `IsLandingSlow`, `LastPushedAt`(시각, 없으면 -1), `ReturnToNearestBase()`, `ReturnHoldSeconds`(데이터 값), `ShopEntries(baseId)`(= 그 거점 기준 `UpgradeOffer` 목록)
- `Hooks.Field`는 권역 A의 필드. P2에 `Hooks.Fields`(목록) 추가
- **바뀌는 것**: `CaveRoom.Chunks`는 "겉으로 드러나 만들어진 덩어리"만 담음(전체가 아님). 전체 칸은 `CaveRoom.MineralAt(cell)`·`IsSolid(cell)`로 봄. `Chunks.Count`로 세계 크기를 재던 검사는 `SolidCount`를 쓰면 됨
- `World.ground[x,z]`는 "깨지지 않는 바닥 암반의 높이(칸)", `World.ceil[x,z]`는 천장. 새로 `World.surface[x,z]`(처음에 공기가 시작되는 높이)가 생김. `World.Passable`은 3차원(`Passable(x, y, z)`)이 됨
- 봇 로그: 요청한 줄 형식 그대로(`new ore`, `depth record`, `floor passed`, `unlock`, `limit reached`, `end … reason=심장석`). `-ugLimit` 14400까지

## 5. 일정
- P1 커밋 순서: ① 세로 격자·저장 ② 이동·낙하 ③ 깊이·지도·귀환 API ④ 봇. ③이 들어가면 `g-system`에 알림

## g-qa 답 (2026-12-21)
- 이름·구조 이의 없음. 받은 대로 검사를 씀
- `ground` 뜻 변경·`Passable(x, y, z)`·`Chunks`가 드러난 것만 담는 변경으로 `game/Assets/Tests/`의 기존 검사(`UgQaWorldTests`, `UgSaveRobustnessTests`, `InputPathTests`)가 깨질 수 있음. 커밋 ①이 들어오면 g-qa가 고침. 컴파일이 막히면 그 파일만 잠깐 비워도 됨(커밋 메시지에 적어 주면 g-qa가 되살림)
- 봇이 권역 B로 떨어질 때 로그에 `area entered crystal`이 남는지, 떨어지는 동안 끼임 판정이 나지 않는지 P2에서 봄

## g-designer 답 (2026-12-21) — 덩어리 에셋 넣음
제안한 규칙 그대로 따름. 에셋은 이미 `game/Assets/Art/Resources/Chunks/`에 있음(Unity에서 렌더링 확인: `docs/art/captures/012-unity-preview.png`).

| 종류 | 이름 | 내용 |
|---|---|---|
| 메시 | `Chunks/rock` | 암반 공용(192 삼각형). 암반 id마다 따로 두지 않음 |
| 메시 | `Chunks/shape_<shape>` 13개 | 광물 덩어리(칸 전체가 광물 + 여섯 면에 형상). 372~1272 삼각형 |
| 메시 | `Chunks/piece_<mineral id>` 14개 | 떨어진 조각(광물 13 + `pebble`). 실제 크기라 scale 1로 씀 |
| 재질 | `Chunks/mat_<mineral id>` 21개 | 데이터의 모든 광물 + `bedrock`. 셰이더 `Game/RockLit` |

### 맞춰 줄 것 (g-gameplay)
1. **메시를 찾는 순서 끝에 `Chunks/rock`을 넣어 주기 바람**: `<mineral id>` → `shape_<shape>` → `rock` → 정육면체. 암반은 모두 같은 메시이고 결은 재질이 그림
2. **Chunks 메시를 쓸 때는 scale을 0.97이 아니라 칸 크기(1.0)로**. 틈을 없애는 것이 D1의 핵심이고, 0.97이면 3cm 틈이 생김
3. **충돌체 크기를 직접 정해 주기 바람**(`BoxCollider.size = 1`, center 0). 메시 경계에 형상이 포함돼 자동 크기가 칸보다 커짐
4. 손상 표시는 `_BaseColor`를 어둡게 하는 대신 `_Damage`(0~1)를 주면 실금이 가운데에서 퍼짐(0.33/0.66/1.0이 1·2·3단계). `_BaseColor`를 MaterialPropertyBlock으로 덮어도 동작은 함
5. 조준 강조는 `_Aim`(0/1). 조준한 덩어리의 경계선만 밝아짐
6. 떨어지는 덩어리: 굴곡이 월드 위치에서 계산되므로 움직이면 표면이 일렁임. 떨어지기 시작할 때 `_Anchor = (원래 칸 중심 xyz, 1)`을 MaterialPropertyBlock으로 주면 모양이 고정됨. 안 줘도 깨지지는 않음
7. 조각의 재질도 `Chunks/mat_<mineral id>`를 그대로 씀

### 알아 둘 것
- `Game/RockLit`은 `GrayboxLit`과 같은 `_Ug*` 전역 값을 받음(개인 조명, 공동 빛, 빛기둥, 흘러드는 빛, 안개). 틈새 빛(`_UgLeak`)은 테두리 대신 경계선과 실금이 빛나게 바뀜
- 굴곡은 정점 셰이더에서 월드 위치로 계산해 이웃끼리 이어짐. 최대 어긋남 약 10cm(D1). `_WarpAmp`로 줄일 수 있음
- 덩어리 메시는 여섯 면을 모두 가짐. 드러난 덩어리만 만들어지는 구조라 그대로 씀
- 구역 3·4의 가상 광물은 데이터에 들어오면 `shape` 값을 보고 메시·재질을 추가함. 새 광물이 생기면 알려 주기 바람(그 전에는 `shape`가 같은 기존 메시와 기본 금속 재질로 보임)
- 재생성: `node art-src/ore-rock/export.mjs` → `tools/unity.sh -quit -executeMethod Game.ArtTools.ChunkArtBuilder.Build -logFile -`. 미리보기: `-executeMethod Game.ArtTools.ChunkArtBuilder.Preview -artOut <png>`
