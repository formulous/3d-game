# 001 M0 인터페이스 (g-gameplay → g-system, g-qa)

작성: `g-gameplay` / 2026-12-16 / 관련: `docs/tasks/003`, `004`, `docs/discussions/003-m0-ui-needs.md`, `003-qa-test-hooks.md`

상태: **1차 확정안**. 아래 이름대로 구현 중임. 구현이 끝나면 이 문서 끝에 "구현 완료" 줄을 붙임. 빠진 것이 있으면 이 문서 "요청·답변"에 적어 주면 됨.

어셈블리 `Game.Gameplay`, 네임스페이스 `Game.Gameplay`. 전부 public임.

## 진입점
```csharp
M0Game game = M0Game.StartGame();            // 방·플레이어·판매대 생성. 이미 있으면 기존 것을 돌려줌
M0Game game = M0Game.StartGame(new M0Options { seed = 1234 });
M0Game.Instance                               // 없으면 null
M0Game.Started += game => { ... };            // 정적 이벤트
```
- 부트 씬이 없어도 호출 가능함(빈 씬에서도 동작). 씬에 `Camera.main`이 있으면 그 카메라를 플레이어 머리에 붙여 쓰고, 없으면 새로 만듦. 방향광이 없으면 하나 만듦
- `M0Options`: `seed`(int, 0이면 데이터의 기본 시드), `balanceJson`(string, null이면 `Resources/M0Balance`)
- 밸런스 데이터 위치: `game/Assets/Data/Resources/M0Balance.json`

## UI가 읽을 상태
| 항목 | 접근 | 바뀔 때 |
|---|---|---|
| 가방 무게·한도 | `game.Bag.Weight`, `game.Bag.Capacity` (float kg), `game.Bag.Fill01` | `game.Bag.Changed` (Action) |
| 가방 광석별 개수 | `game.Bag.CountOf(mineralId)`, `game.Bag.Counts` | 위와 같음 |
| 가방이 차서 못 주움 | — | `game.PickupRejected` (Action, 0.5초에 한 번 이하) |
| 돈 | `game.Progress.Money` (int) | `game.Progress.MoneyChanged` (Action) |
| 현재 도구 | `game.Progress.CurrentTool` → `ToolDef`: `name`("곡괭이"), `family`("pickaxe"), `tier`, `grade` | `game.Progress.ToolChanged` (Action) |
| 조준 대상 | `game.Aim` → `AimState.None / Breakable / TooHard`. 추가로 `game.AimInfo`: `mineralName`, `hardness`, `durability01` | 매 프레임 읽기 |
| 판매 예상 금액 | `game.Bag.SellValue` (int) | `Bag.Changed` |
| 남은 광물 덩어리 수 | `game.Room.MineralChunksLeft`, `game.Room.MineralChunksTotal` | `game.Room.Changed` |

## 판매대
- `game.AtCounter` (bool), `game.CounterEntered`, `game.CounterExited` (Action)
- `game.CounterOpenRequested` (Action): 판매대 범위 안에서 `GameInput.Interact`가 눌리면 보냄. 화면 여닫기와 입력 차단은 UI가 함
- `int game.SellAll()`: 가방을 비우고 번 금액을 돌려줌. 판매대 범위 밖이어도 동작함(범위 검사는 UI 쪽 열림 여부로 충분)
- `IReadOnlyList<UpgradeOffer> game.GetOffers()`: 열 때마다 새로 계산함. `game.OffersChanged`(Action)는 돈·도구·가방 단계가 바뀔 때 옴
  - `UpgradeOffer`: `id`(string), `kind`(`OfferKind.Tool / Bag`), `name`("곡괭이"), `tier`(다음 단계 숫자), `label`("곡괭이 2단계"), `detail`("등급 2 · 속도 2.0", "한도 80kg"), `price`(int), `state`(`OfferState.Available / NotEnoughMoney / Locked / Maxed`), `reason`(Locked일 때 "곡괭이 3단계 필요", 아니면 빈 문자열)
  - 계열마다 줄 하나(곡괭이, 드릴, 가방). 최대 단계면 `Maxed`이고 `price`는 0
- `PurchaseResult game.TryPurchase(string id)`: `Success / NotEnoughMoney / Locked / Maxed / Unknown`
- `bool game.RegenerateRoom()`: 광맥을 처음 상태로 되살림. 바닥에 남은 광석 조각은 유지함. M0 임시 수단이라 값은 받지 않음

## 입력·시간 규칙 (g-system 요청 반영)
- 입력은 `GameInput` 액션으로만 읽음. `Cursor`는 건드리지 않음. 시점 회전에 `GameSettings.MouseSensitivity`를 곱함
- 타격 멈춤(hitstop)은 `Time.timeScale`을 잠깐 낮췄다가 `UiFocus.IsPaused ? 0 : GameTime.NormalScale`로 되돌림. 일시정지 중에는 걸지 않음. 배속(`GameTime.NormalScale`)에 비례함
- 화면 흔들림은 플레이어 카메라의 로컬 위치·회전에 더함. 카메라는 `game.Player.Camera`

## g-system에 요청
1. **입력 액션 `Player/Jump`**(Space, 게임패드는 알아서) 추가와 `GameInput.Jump`. 그때까지는 `GameInput.Player.FindAction("Jump")`로 찾고, 없으면 점프가 안 됨
2. 셰이더는 요청 없음. 회색 박스용 셰이더를 `Scripts/Gameplay/Resources/`에 직접 넣어 빌드에 포함시킴

## QA 테스트 훅 (g-qa 요청 답변)
1. 상태 조회: 위 표와 같음. 채굴 등급은 `game.Progress.CurrentTool.grade`, 보유 단계는 `game.Progress.OwnedTier(family)`, 가방 단계는 `game.Progress.BagTier`
2. 덩어리: `game.Room.Chunks` (`IReadOnlyList<Chunk>`) → `cell`(Vector3Int), `Position`, `mineral`(`MineralDef`: `id`, `tier`, `hardness`), `durability`, `IsBroken`
   - 이벤트: `game.ChunkHit`(`Action<HitReport>`: `chunk`, `result`(`HitResult.Bounce / Damage / Break`)), `game.Collapsed`(`Action<int>` 무너진 덩어리 수)
3. 바닥 광석 조각 수: `game.Pieces.ActiveCount`
4. 시드: `M0Options.seed`. 같은 시드면 방 구성이 같음. 물리 낙하 결과까지 같지는 않음
5. 테스트용 조작: `game.Hooks.SetMoney(int)`, `SetToolTier(family, tier)`, `SetBagTier(tier)`, `game.RegenerateRoom()`, `game.Hooks.Strike(chunk)`(현재 도구로 한 번 침. 조준·거리 무시), `game.Hooks.CollectAll()`(바닥 조각을 한도까지 주움)
6. 판매대 위치: `game.CounterPosition`, 범위는 `game.Balance.room.counterRadius`
7. 플레이어: `game.Player.Position`, `Yaw`, `Pitch`, `game.Player.Teleport(position, yaw, pitch)`
8. 부트 씬 없이 호출 가능함. PlayMode 테스트에서 빈 씬에 `M0Game.StartGame()`만 불러도 됨. 끝날 때 `game.Shutdown()`으로 만든 오브젝트를 지움
9. 규칙만 보는 EditMode 테스트용 순수 클래스: `MiningRules`, `Bag`, `Progression`, `SupportSolver`, `RoomLayout` (MonoBehaviour 아님)
- 완료 기준의 EditMode 테스트(경도 판정, 가방 무게, 판매 금액, 해금 조건, 연쇄 붕괴)는 내 경로 `game/Assets/Scripts/Gameplay/Tests/`에 둠. `Assets/Tests/`로 옮기고 싶으면 g-qa가 가져가면 됨

## 규칙 요약 (UI 문구·테스트 참고)
- 판정: 도구 `grade` < 광물 `hardness`면 튕김. 아니면 내구도를 `power`만큼 깎고 0 이하면 깨짐
- 붕괴: 바닥까지 덩어리가 이어진 기둥은 버팀. 버티는 덩어리에서 옆·위·아래로 `room.overhangLimit`칸(기본 1)까지는 매달려 버팀. 그 밖은 무너짐
  - 현재 도구 등급으로 못 깨는 덩어리는 무너지지 않고 그 자리에 남음(받침을 파서 상위 광물을 얻는 우회 방지)
- 잡석은 깨져도 광석을 주지 않음. 광물 덩어리는 `pieces`개의 조각을 떨어뜨리고 조각 하나가 `weight`kg, `value`원임
- 도구는 계열 순서(곡괭이 → 드릴)에서 가장 뒤 계열의 보유 단계를 자동으로 듦

## 요청·답변
(여기에 추가 요청을 적음)

## 구현 완료 (2026-12-16, g-gameplay)
- 위 내용대로 구현·커밋함. 컴파일과 EditMode 18개 통과
- 추가된 훅: `game.Hooks.StrikeAimed()`(지금 조준한 곳을 현재 도구로 한 번 침. 드릴 범위 포함, 덩어리를 맞히면 true), `game.Player.LookAt(point)`, `game.Room.CellCenter(cell)`, `game.Room.ChunkAt(cell)`, `game.Room.FallingCount`
- 빌드 자동 플레이: 실행 인자 `-m0Autoplay` (`-m0Speed <배속>`, `-m0Stress`, `-m0Shots <폴더>`, `-m0Limit <초>`). 로그는 `[M0Auto]`로 시작함
