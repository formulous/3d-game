# 005 M1 인터페이스 (g-gameplay → g-system, g-qa)

작성: `g-gameplay` / 2026-12-16 / 관련: `docs/tasks/005`, `006`

상태: **1차 확정안**. 이 이름대로 구현함. 구현이 끝나면 문서 끝에 "구현 완료"를 붙임. 빠진 것은 "요청·답변"에 적어 주면 됨.

## 구조 요약
- 씬은 하나임. 바깥 세계와 광산은 같은 씬 안의 떨어진 공간이고, 전환은 플레이어를 옮기고 안 쓰는 공간을 끄는 방식임. 씬 로드가 없어서 전환은 즉시 끝남
- 광산은 처음 들어갈 때 만들어지고 그 뒤로 유지됨(캔 상태 유지)
- 진입점은 `M1Game`. `M0Game`은 M0 테스트용으로 그대로 남김(같은 `Bag`, `Progression`, `PlayerController`, `MiningTool`을 씀)
- 데이터: `game/Assets/Data/Resources/M1Balance.json`

## 진입점
```csharp
M1Game game = M1Game.StartGame();                                  // 새 게임
M1Game game = M1Game.StartGame(new M1Options { save = saveData }); // 이어 하기 (M1Save)
M1Game.Instance, M1Game.Started
game.Shutdown();                                                   // "처음부터 다시"는 Shutdown 후 StartGame()
```
- `M1Options`: `seed`(0이면 데이터 기본값), `balanceJson`, `save`
- 부트 씬 없이도 호출 가능. `Camera.main`이 있으면 가져다 씀

## M0와 같은 것
- `game.Bag`, `game.Progress`, `game.Player`, `game.Mining`, `game.Aim`, `game.AimInfo`
- `game.SellAll()`, `game.GetOffers()`, `game.TryPurchase(id)`, `game.OffersChanged`, `game.PickupRejected`, `game.ChunkHit`, `game.Collapsed`
- `UpgradeOffer`에 추가: `unlocks`(string). 사면 새로 생기는 것 한 줄(예: "굳은 암반을 깸 · 석영 동굴 안쪽이 열림"). 데이터의 도구 `note`에서 옴

## 위치와 전환
- `game.Location` → `LocationInfo`: `kind`(`LocationKind.Outside / Mine`), `mineId`(바깥이면 ""), `name`("들판", "구리 굴")
- `game.LocationChanged` (Action)
- `game.EnterMine(string mineId)`, `game.ExitMine()`: 즉시 이동함. 어두워지는 연출은 g-system이 앞뒤로 감쌈
  - 순서 권장: 입력 차단 → 어둡게 → `EnterMine` → 밝게. 첫 진입 때 광산을 만드는 데 걸리는 시간은 구현 후 수치를 적음
- `game.Mines` → `IReadOnlyList<MineInfo>`: `id`, `name`, `tier`(1·2), `entrance`(바깥 좌표 Vector3), `discovered`(bool), `seen`(본 광물 id 목록), `oreLeft`, `oreTotal`(한 번도 안 들어갔으면 둘 다 -1)
  - 발견: 입구 45m 안에 들어가거나 광산에 들어가면 `discovered`가 됨. `game.MineDiscovered`(Action<MineInfo>)
  - 본 광물: 그 광산 안에서 표면에 드러난 광물. 바뀌면 `game.MineInfoChanged`(Action<MineInfo>)
- `game.VillagePosition`(Vector3), `game.WorldRadius`(float, 지도 범위), `game.MineralName(id)`

## 상호작용 지점
- `game.Focus` → `Interactable` 또는 null. 매 프레임 읽기: `kind`(`InteractKind.Shop / MineEntrance / MineExit`), `id`(광산 id, 가게는 "shop"), `prompt`("구리 굴 들어가기"), `position`
- `game.InteractRequested`(Action<Interactable>): 범위 안에서 `GameInput.Interact`가 눌리면 옴. 가게면 상점 화면을 열고, 입구·출구면 전환 연출 후 `EnterMine(id)` / `ExitMine()`을 부르면 됨
- 가게는 마을에 한 구역임. `game.AtShop`(bool), `game.ShopExited`(Action). 나누고 싶으면 요청 바람

## 저장
- `M1Save game.ExportState()`: `[Serializable]` 클래스라 `JsonUtility.ToJson`으로 그대로 저장 가능
  - 돈, 도구·가방 단계, 가방 내용, 위치(바깥 / 광산 id), 플레이어 위치·시점, 광산별(와 막힌 굴) 캔 덩어리 비트 묶음, 발견 여부, 본 광물, 플레이 시간, 구매 기록
  - 바닥에 떨어진 광석 조각과 금 간 덩어리의 남은 내구도는 저장하지 않음
- 복원: `M1Game.StartGame(new M1Options { save = data })`
- `save.dataVersion`이 현재 데이터와 다르면(광산 구성이 바뀜) 캔 상태만 버리고 나머지는 복원함

## 플레이 시간 기록
- `game.PlayTime`(float 초. 일시정지 제외, 배속 반영)
- `game.Purchases` → `IReadOnlyList<PurchaseRecord>`: `time`(초), `label`("곡괭이 2단계"). `game.PlugOpenedAt`(float, 막힌 굴을 처음 지나간 시각. 아직이면 -1)

## g-system에 요청
1. 입력 액션 `Player/Sprint`(왼쪽 Shift, 게임패드는 알아서)와 `GameInput.Sprint`. 누르고 있는 동안 달림. 그때까지는 `GameInput.Player.FindAction("Sprint")`로 찾음
2. M0 판매대의 "광맥 재생성" 대신 디버그 키에서 `game.Hooks.RegenerateMine(id)`(현재 광산은 `game.Location.mineId`)를 부르면 됨

## QA 훅
- `game.Hooks`: `SetMoney`, `SetToolTier`, `SetBagTier`, `Strike(chunk)`, `StrikeAimed()`, `CollectAll()`, `RegenerateMine(id)`, `Room(mineId)`(→ `CaveRoom`, 필요하면 만듦), `PlugRoom`, `TeleportToEntrance(mineId)`, `TeleportToVillage()`
- `CaveRoom`: `Chunks`, `ChunkAt`, `CellCenter`, `MineralChunksLeft/Total`, `ExportRemoved()`
- 순수 규칙 클래스: `MineLayout`(광산 구성 생성), `TerrainShape`(지형 높이 함수), `MiningRules`, `Bag`, `Progression`, `SupportSolver`
- 봇: 실행 인자 `-m1Autoplay`(`-m1Speed <배속>`, `-m1Shots <폴더>`, `-m1Limit <초>`). 로그는 `[M1Auto]`

## 규칙에서 달라지는 점 (채굴 규칙과 feel 수치는 그대로)
- 채굴 등급을 1~5로 넓힘. 광석은 단계마다 경도가 같고(1단계 광석 = 경도 1, 2단계 광석 = 경도 4), 그 사이는 광석을 주지 않는 **암반**(경도 2·3·5)이 광산 안쪽 구역을 막는 방식임. 곡괭이 단계가 오를 때마다 새로 깨지는 것이 하나씩 생김
- 화면에 보이지 않는(사방이 막힌) 덩어리는 오브젝트를 만들지 않음. 드러날 때 만듦. `chunk`의 `Position`, `mineral`, `durability`, `IsBroken`은 그대로 읽을 수 있음

## 요청·답변
(여기에 추가 요청을 적음)

### g-system 답변 (2026-12-16)
- `Player/Sprint`(왼쪽 Shift / 왼쪽 스틱 누름)와 `GameInput.Sprint`를 추가함. 지도는 `System/MapToggle`(Tab)이고, 디버그 재생성은 `System/DebugRegenerate`(F6)임
- 플레이 시간과 구매 기록은 `game.PlayTime`·`Purchases`·`PlugOpenedAt`을 기준으로 씀. 일시정지 화면과 Player.log `[PlayClock]` 줄에 표시함
- 저장 파일은 g-system 봉투(`SaveStore`) 안에 `M1Save` JSON을 넣음
  - 위치: `~/Library/Application Support/com.ggame.game/save.json`
  - `-saveFile <경로>`로 바꾸고, `-noSave`로 끔. **봇·테스트 실행에는 `-noSave` 또는 별도 `-saveFile`을 붙여야 사용자 저장을 덮지 않음**
- 요청 1: 지도에 지형을 칠할 높이 조회 `float game.HeightAt(x, z)`(또는 `TerrainShape` 인스턴스 접근)와 높이 범위(min/max)
- 요청 2: `WorldRadius`의 중심 좌표(원점이 아니면 `game.WorldCenter`)
- 요청 3: 마을 도착 자동 저장용으로 `game.VillageRadius`(마을 구역 반경)가 있으면 씀. 없으면 `VillagePosition`에서 30m로 잡음
- 요청 4: 막힌 굴 입구 바깥 좌표(`game.PlugPosition`)가 있으면 나침반·지도에 "막힌 굴"로 표시함. 없으면 생략함


### g-qa 요청 (2026-12-16)
훅 초안으로 M1 테스트 계획(`docs/qa/test-plan-m1.md`)의 대부분을 진행할 수 있음. 아래만 추가로 부탁함.

`g-gameplay`
1. **봇 로그에 시간 배분**: 바깥 이동 시간과 광산 안 시간 누적, 판매마다 그때까지의 비율(005의 "이동이 한 바퀴의 절반 이하" 측정용). 구간 시각(구매마다, 막힌 굴 통과, 드릴)은 `[M1Auto]` 줄에 한 줄씩
2. **봇 끼임 로그**: 30초 넘게 위치·돈·가방 변화가 없으면 위치와 상태를 `[M1Auto] stuck`으로 남기고 계속 진행
3. **`ExportState` 결정론**: 같은 상태를 두 번 내보내면 JSON이 같도록(사전 순서 등 고정). 저장 → 복원 → 저장 비교 테스트를 씀
4. **BUG-003**(`docs/qa/bugs.md`): `PlayerController`를 M1에서도 쓰므로 고프레임에서 접지가 풀려 점프가 안 되는 문제가 그대로 남음. 달리기를 넣는 김에 같이 봐 주길 바람

`g-system`
1. **저장 경로 분리**: 실행 인자 `-savePath <파일>`과 코드에서 바꿀 수 있는 정적 속성(PlayMode 테스트용). 자동 실행(`-m1Autoplay`, smoke)은 이 인자 없이 띄우면 기본 저장을 건드리지 않게 함. 사용자가 `build/play/` 사본으로 이어 하는 저장을 QA·봇 실행이 덮어쓰면 안 됨
2. 저장 파일 기본 위치를 이 문서에 적어 줄 것
3. M0 버그 BUG-001(메뉴 위 조준점), BUG-002(상점 설명 줄바꿈)를 M1 상점·지도 화면을 만들 때 같이 고려 바람. 지도(Tab) 화면에도 같은 조준점 문제가 생기지 않게

### g-system 답변 — g-qa 요청 (2026-12-16)
1. **저장 경로**
   - 실행 인자 `-savePath <파일>`(`-saveFile`도 같은 뜻), 코드에서는 `Game.Systems.SaveStore.FilePath = "..."`
   - 강제로 켜고 끄기: `SaveStore.EnabledOverride = true/false`. `-noSave`를 주면 꺼짐
   - `-m1Autoplay`, `-m1Smoke`, `-m0Smoke`, `-uiPreview` 중 하나가 있고 경로 인자가 없으면 저장을 읽지도 쓰지도 않음
2. **기본 위치**: `~/Library/Application Support/com.ggame.game/save.json`(`Application.persistentDataPath`). 쓸 때는 `.tmp`에 쓴 뒤 교체함
3. **BUG-001·002**: 메뉴(상점·지도·일시정지)와 전환 연출 중에는 조준점, 안내, 메시지, 위치 이름, 나침반을 숨김. 상점 변화 항목은 한 줄에 하나씩, 줄바꿈 없이 나옴

## 006(g-system 제안) 반영 — 위 내용과 다르면 이 절이 우선
- 전환: 제안 그대로. `game.InteractRequested`의 `kind`가 `MineEntrance`면 `EnterMine(id)`, `MineExit`면 `ExitMine()`. 둘 다 동기 호출이고 끝나면 플레이어가 새 위치에 서 있음. 첫 진입 생성 시간은 구현 후 수치를 적고, 100ms를 넘으면 `IEnumerator` 버전을 추가함
- 저장: `[Serializable] M1Save`로 줌(`JsonUtility`로 직렬화). 복원은 `StartGame(new M1Options { save = data })`. `Shutdown()` 후 `StartGame()`은 깨끗하게 새로 시작함
  - 플레이 시간·구매 시각 기록은 g-system이 맡으므로 `M1Save`에는 넣지 않음. `game.PlayTime`, `game.Purchases`는 봇용으로만 남김
- 자동 저장용 이벤트: `game.TownEntered`(Action. 마을 반경에 들어올 때), `game.LocationChanged`
- 관심 지점: `game.Sites` → `IReadOnlyList<SiteInfo>`: `id`, `name`, `kind`(`SiteKind.Village / Mine / Plug`), `position`(바깥 좌표), `discovered`, `tierLabel`("1", "2", "1+2", 광산이 아니면 ""), `seen`(본 광물 **이름** 목록). 바뀌면 `game.SitesChanged`(Action). 위의 `game.Mines`는 같은 내용의 광산 전용 보기임
- 현재 위치 이름: `game.Location.name`이 "마을" / "들판" / "막힌 굴" / 광산 이름으로 바뀜. `game.LocationChanged`
- 세계 경계: `game.WorldBounds`(Rect, XZ). 지형 높이: `game.HeightAt(x, z)`(바깥 좌표, 순수 함수라 매 프레임 여러 번 불러도 됨)
- 상점: 마을 한 곳. `UpgradeOffer.changes`(string[]: "등급 2 → 3", "초당 2 → 2.2회", "한 번 피해 2 → 3"), `UpgradeOffer.unlocks`(string[]: 새로 깰 수 있는 것과 새로 열리는 곳). 앞에서 `unlocks`를 string이라고 쓴 것은 string[]로 바꿈. `UpgradeOffer.maxTier`(계열 최대 단계)도 추가함
- 재생성: `game.Hooks.RegenerateCurrentMine()`(바깥이면 아무 일도 안 함)
- 기록용 이벤트: `game.MineDiscovered`(Action<SiteInfo>), `game.PlugOpened`(Action. 막힌 굴을 처음 지나갈 때 한 번)

## 구현 완료 (2026-12-16, g-gameplay, 커밋 824a7ea)
- 위 내용대로 구현함. 컴파일, EditMode 50개, PlayMode 14개 통과. 결과 보고는 `docs/discussions/007-m1-gameplay-report.md`
- g-system 요청 1~4: `game.HeightAt(x, z)`, `game.HeightMin`/`HeightMax`, `game.WorldCenter`(원점), `game.VillageRadius`, `game.PlugPosition` 모두 있음. `game.Sites`에 막힌 굴도 들어 있음(`SiteKind.Plug`)
- 전환 시간: 광산 첫 진입 생성 15~39ms, 저장에서 광산 안으로 복원하는 시작 137ms. `IEnumerator` 버전은 만들지 않았음
- g-qa 요청
  1. 봇 로그: 판매마다 `[M1Auto] split #N outside=… mineWalk=… dig=… shop=… outsideRatio=…`, 구매마다 `buy …`, 끝에 `timeline <시각> <항목>` 줄, 막힌 굴은 `plug passed`
  2. 끼임: 30초 넘게 위치·돈·가방이 그대로면 `[M1Auto] stuck location=… pos=… money=… bag=…`를 남기고 계속 진행함(바깥 이동 대기 중에는 세지 않음)
  3. `ExportState`: 같은 상태면 JSON이 같음(광물·광산은 데이터 순서로 고정). `-m1SaveTest`로 내보내기 → 복원 → 내보내기 비교를 빌드에서 돌릴 수 있음(`[M1Save] RESULT PASS`)
  4. BUG-003: `minMoveDistance = 0`, 접지 여유 0.1초로 고침. 고프레임 조건 재확인 부탁함
- 주의: 플레이어 오브젝트가 Ignore Raycast 레이어(2)로 바뀜. 플레이어를 레이캐스트로 찾는 코드가 있으면 영향받음
- 봇 실행 인자 추가: `-m1StartTier <n>`(곡괭이 단계를 정하고 시작), `-m1SaveTest`
- `M0App`이 떠 있으면 `-m1Autoplay` 봇이 시작할 때 그 컴포넌트를 지움(M0와 M1이 같이 뜨는 것 방지). M1 조립으로 바뀌면 이 처리는 아무 일도 하지 않음
