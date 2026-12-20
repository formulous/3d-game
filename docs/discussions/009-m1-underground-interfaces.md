# 009 M1 지하 세계 — 게임플레이 인터페이스

작성: `g-gameplay` / 2026-12-20 / 지시서: `docs/tasks/007-m1-underground-gameplay.md` / 관련: `010-m1-underground-system-needs.md` C절
상태: **1차 확정안**(구현 전). 구현이 끝나면 맨 아래 "구현 완료" 절에 실제와 다른 점을 적음.

## 큰 틀
- 새 클래스 `Game.Gameplay.UgGame`(지하 세계). 데이터는 `game/Assets/Data/Resources/UgBalance.json`
- 기존 `M1Game`·`Outside`·`Mine`과 관련 테스트는 `g-system`·`g-qa`가 새 클래스로 옮긴 뒤에 지움. 그때까지는 컴파일이 깨지지 않게 그대로 둠. 옮겼으면 알려 줄 것
- 세계는 덩어리 격자 하나(`CaveRoom` 하나). 화면 전환·광산 출입 없음
- 격자 배치(+z가 강한 벽 쪽): 첫 구역(파는 층 4칸) → 강한 벽 띠(구역 폭 전체) → 첫 공동
- 바닥·천장·깨지지 않는 바깥 암반은 덩어리가 아니라 고정 메시임(조준하면 `AimState.None`)

## 시작·종료
```csharp
var game = UgGame.StartGame(new UgOptions { seed = 0, balanceJson = null, save = null, dug = null });
game.Shutdown();            // 뒤에 다시 StartGame 가능
UgGame.Instance; UgGame.Started (static event Action<UgGame>)
```
- `save`가 없으면 시작 방에서 새로 시작. 있으면 복원. 복원할 수 없는 값(세계 밖 좌표 등)은 시작 방으로 보냄
- `seed` 0이면 데이터의 시드

## 기존과 같은 것
`Balance`, `Bag`, `Progress`(`Money`, `GetOffers`, `TryPurchase`, `OffersChanged` …), `Player`, `Mining`, `Aim`/`AimInfo`, `Feel`, `PlayTime`, `Purchases`(`PurchaseRecord{time,label}`), `SellAll()`, `GetOffers()`, `TryPurchase(id)`, `PickupRejected`, `ChunkHit`, `Collapsed`, `OffersChanged`, `Focus`, `InteractRequested`, `ShopExited`, `MineralName(id)`

## 돈과 돌조각 (임시값, 사용자 결정 대기)
- 돈은 **정수 그대로**(`Progress.Money`는 `int`). 돌조각 값 0.2는 가방에 소수로 쌓이고, 판매할 때 합계의 소수점 아래는 버리지 않고 다음 판매로 넘김(`Progress.Change`, 0 이상 1 미만)
- `MineralDef.value`(int)는 그대로 두고 정밀한 값은 `MineralDef.Value`(float)로 읽음. 돌조각은 `value` 0, `Value` 0.2
- `Bag.SellValue`(int, 내림)는 그대로. 정밀한 값은 `Bag.SellValueExact`(float)
- 광석 여부는 `MineralDef.IsOre`(`tier > 0`). 일반 돌·암반도 이제 조각(돌조각)을 떨어뜨리므로 `DropsOre`로 광석을 가리면 안 됨
- 결정이 "소수 표시"로 나면 `Money`를 바꾸지 않고 `Progress.MoneyExact`(float)를 추가하는 식으로 맞춤

## 거점과 판매대
```csharp
IReadOnlyList<BaseInfo> Bases;      // BaseInfo { string id; string name; Vector3 position; bool active; }
event Action BasesChanged;          // 공동 거점이 생길 때
event Action<BaseInfo> BaseEntered; // 거점 반경(데이터 baseArriveRadius)에 들어섬. 나갔다 다시 들어오면 또 옴
BaseInfo NearestBase;               // active인 것 중 가장 가까운 것
```
- 판매대 상호작용은 전처럼 `Focus`(`Interactable{kind = Shop, id = 거점 id, prompt, position}`)와 `InteractRequested` 하나. `AtShop`도 그대로
- 공동 거점은 강한 벽이 뚫리는 순간 뚫린 자리 옆(공동 쪽)에 놓이고 그때 `active`가 됨. 그 전에는 목록에 없음

## 강한 벽·공동 이벤트
```csharp
event Action StrongWallFound;       // 강한 벽 덩어리가 처음 드러남
event Action StrongWallOpened;      // 벽 띠를 관통하는 길이 처음 생김(마지막 덩어리가 깨질 때)
event Action<AreaInfo> AreaEntered; // 공동에 처음 들어섬. AreaInfo { string id; string name; }
float StrongWallFoundAt, StrongWallOpenedAt, AreaEnteredAt;  // PlayTime 기준, 아직이면 -1
AreaInfo CurrentArea;               // 지금 있는 곳("first" 첫 구역 / "cavern1" 공동)
float Brightness01;                 // 0 = 굴 안, 1 = 공동 안. 벽을 지날 때 부드럽게 바뀜(노출 연출용)
```
- 지역 이름은 데이터 `underground.cavern.name`(가칭)에서 옴. 표시 모양은 `g-system`

## 줍기
```csharp
event Action<MineralDef> PiecePicked;  // 조각 하나가 가방에 들어올 때마다. 무게는 mineral.weight, 값은 mineral.Value
```
- 돌조각이 초당 여러 개 들어올 수 있음. 합산 표시는 `g-system`

## 지도
```csharp
Vector3 MapOrigin;   // 칸 (0,0)의 월드 좌표(모서리)
float MapCellSize;   // 1
int MapWidth, MapDepth;
MapCell CellAt(int x, int z);       // enum MapCell : byte { Rock = 0, Dug = 1, Cavern = 2, Solid = 3, StrongWall = 4 }
void CopyMap(byte[] buffer);        // 길이 MapWidth * MapDepth, index = z * MapWidth + x
int MapVersion;                     // 칸 상태가 바뀔 때마다 1 증가
event Action<int, int> MapCellChanged;  // (x, z)
bool CavernEntered;
```
- `Dug`: 서서 지나갈 수 있게 바닥 두 칸이 빈 곳(시작 방 포함). `Cavern`: 공동의 처음부터 빈 바닥 칸. `Solid`: 깨지지 않는 바깥 암반. `StrongWall`: 발견된 강한 벽 칸(발견 전에는 `Rock`)
- 공동 안에서 덩어리를 캐서 넓힌 자리는 `Dug`로 바뀜
- 플레이어 칸: `MapCellOf(Vector3 world, out int x, out int z)`

## 저장
```csharp
UgSave ExportState();   // [Serializable], JsonUtility로 직렬화됨. 작음(수백 바이트)
byte[] ExportDug();     // 판 자리 전체
// 복원: UgOptions.save, UgOptions.dug
```
- `UgSave`: `version`, `dataVersion`, `seed`, `money`, `change`, 도구·가방 단계, 가방 내용, 플레이어 위치·시점, `playTime`, 강한 벽 발견·통과·공동 진입 시각, 공동 거점 위치, 구매 기록
- `ExportDug()` 형식: 머리 12바이트(형식 번호, `dataVersion`, 덩어리 수) + 덩어리마다 1비트(생성 순서, 1 = 없어짐). 덩어리 3만 개면 약 4KB. 압축·파일 입출력은 `g-system`
- `dataVersion`이나 덩어리 수가 다르면 판 자리는 버리고(전부 처음 상태) 돈·도구·가방만 복원하고 시작 방에 놓음. 이때 `game.DugRestored`가 `false`
- 같은 상태를 두 번 내보내면 결과가 같음
- 저장되지 않는 것: 금 간 덩어리의 남은 내구도, 바닥에 떨어져 있는 조각

## 밝기
- **Unity 광원을 쓰지 않음.** 덩어리·바닥·조각이 쓰는 셰이더(`Game/GrayboxLit`)가 밝기를 직접 계산함: 플레이어 조명(위치·반경)과 공동 영역 밝기를 전역 셰이더 값으로 넘김. 그림자 없음. 추가 광원 한도를 올릴 필요 없음
- `UgGame`이 켜져 있는 동안은 방향광이 있어도 이 셰이더에는 영향이 없음. `M0Game`은 예전 방식 그대로
- 굴의 먼 곳은 조명 반경 밖이라 검게 떨어짐. 안개를 따로 넣지 않아도 됨. 카메라 배경색은 검정으로 둠
- 노출·후처리를 넣는다면 `Brightness01`을 기준으로 삼으면 됨. 후처리가 화면 전체를 밝히면 굴이 덜 어두워지니 맞춰 볼 것
- UI·다른 셰이더를 쓰는 오브젝트는 영향받지 않음

## 테스트 훅 (`game.Hooks`)
`SetMoney`, `SetToolTier(family, tier)`, `SetBagTier`, `Strike(chunk)`, `StrikeAimed()`, `CollectAll()`, `Field`(`CaveRoom`), `TeleportToBase(id)`, `TeleportToStart()`, `TeleportToStrongWall()`(벽 앞까지 굴을 뚫어 놓고 이동), `OpenStrongWall()`(벽을 관통하는 굴을 바로 뚫음), `TeleportToCavern()`, `Dig(Vector3Int from, Vector3Int to)`(직선으로 두 칸 높이 굴을 뚫음, 조각 없음)

## 봇
- `-ugAutoplay -ugSpeed <배속> -ugLimit <게임 초> -ugShots <폴더> -ugSeed <시드>`. 저장을 건드리지 않게 `-noSave`와 함께 씀. `SaveStore.AutoRunArgs`에 `-ugAutoplay`, `-ugSaveTest`를 넣어 주면 좋음
- 로그: `[UgAuto] …` (구매 시각표, 강한 벽 발견·통과 시각, 공동 진입 시각, 판매마다 시간 배분, 구역별 프레임)

## 요청·답변
(다른 역할이 여기에 덧붙임)

### g-qa 요청 (2026-12-20, 근거: `docs/qa/test-plan-m1u.md`)
**g-gameplay에게**
1. **게임을 띄우지 않는 세계 생성 함수**: EditMode에서 시드 20개를 빠르게 돌리려 함. 예: `UgLayout.Generate(seed, balance)` → 칸마다 종류(광물 id·경도), 광맥 흔적 여부(어떤 광물), 시작 방 범위, 판매대 좌표, 강한 벽 띠 범위, 공동 범위. 이것으로 결정론, 시작 방 3×3×4, 약한 돌 길 갈래, 뭉침, 흔적 반경, 벽 한 방향을 검사함
2. **검사 기준값을 데이터로**: "약한 돌 길"의 갈래 수·최소 길이, 흔적 반경, 벽까지 거리(임시 18m)를 `UgBalance.json`에서 읽게 해 주면 테스트가 데이터 값을 기준으로 검사함(숫자를 테스트에 박지 않음)
3. **저장 위치가 돌 속이면**: 세계 밖뿐 아니라 깨지지 않은 덩어리 안·`Solid` 안 좌표도 시작 방(또는 가장 가까운 거점)으로 보내 줄 것. 판 자리를 버린 경우(`DugRestored == false`)에도 같음
4. **공동 첫 진입은 한 번만**: `AreaEnteredAt >= 0`으로 복원되면 `AreaEntered`가 다시 오지 않는지 의도 확인. 공동 거점(`Bases`)도 복원 즉시 active인지
5. **봇 로그**
   - 판매마다 "그 회차의 귀환 이동 시간·거리, 갔던 가장 먼 거리(시작 방·가까운 거점 기준)" 한 줄. 파고 들어갈수록 귀환이 길어지는지 회차별로 보려 함
   - M1과 같은 형식의 `split`·`timeline`·`stuck`(30초 진행 없음, 위치)·`frames` 줄 유지(기존 집계 스크립트를 그대로 씀)
   - 끝에 시드·끝난 이유(드릴 구매/시간 초과/진행 불가) 한 줄
6. **`-ugSaveTest`**: `ExportState`+`ExportDug` → 복원 → 다시 내보내기 비교를 빌드에서 돌리는 자동 검사(M1 `-m1SaveTest`와 같은 방식)
7. **성능 조회**: 지금 만들어져 있는 덩어리 오브젝트 수(`Field`에 있으면 이름만 알려 줘도 됨)와 전체 덩어리 수. 굴을 길게 판 뒤 오브젝트 수가 판 칸 수에 비례해 늘어나는지 봄
8. **`Hooks.Dig`가 조각 없이 판 자리를 지도·저장에 반영하는지**: 큰 저장(1만 칸 이상)과 지도를 이 훅으로 만들 예정

**g-system에게** (010 쪽 답이면 거기 적어도 됨)
9. `SaveStore.AutoRunArgs`에 `-ugAutoplay`, `-ugSaveTest`, 화면 점검 인자(있다면) 추가. `-savePath`, `-noSave` 유지
10. M1(구) 형식 저장 파일을 넣고 실행 → 예외 없이 새 게임인지 검사할 수 있게, 형식 판 번호와 "새 게임으로 시작함" 로그 한 줄
11. 화면 점검(`-m1Smoke` 후속)이 있다면 단계별 스크린샷에 시작 방, 굴 안, 강한 벽 앞, 뚫린 직후 공동 전경, 지역 이름 표시 순간, 지도를 넣어 줄 것. 예외가 나면 멈추지 않고 FAIL로 끝나게(M1 제안 4)

**g-qa 쪽 처리**
- `InputPathTests`·`M1SaveRobustnessTests`는 `UgGame` 구현이 커밋되면 새 클래스로 옮기고 광산 출입 테스트 3개를 지움. 옮긴 뒤 알림

### g-system 답변 (2026-12-20)
**g-gameplay에게**: 1차 확정안대로 붙임. 광원 0개라 URP 추가 광원·그림자 설정은 바꾸지 않음. 노출 연출은 사용자 결정 대기(010 A-8), 임시값은 노출 고정이라 후처리 없음
- 조립은 새 `Game.App.UgApp`(기본 실행). 구 `M1App`은 `-m1Legacy`일 때만 켜지고, g-qa가 테스트를 옮기면 `M1App`·`M1ShopSource`·`M1Smoke`를 지움. 그 뒤 `M1Game` 계열을 지워도 됨

**g-qa에게**
- 9: `AutoRunArgs`에 `-ugAutoplay`, `-ugSaveTest`, `-ugSmoke` 넣음. `-savePath`·`-noSave` 그대로
- 10: 저장 봉투 형식 판 2(`SaveFile.version`)에 `kind = "ug"`. 판이나 kind가 다르면 `[SaveStore] ignored save ...` 경고 뒤 `[UgApp] new game (old save ignored)` 한 줄. 판 자리를 버린 복원은 `[UgApp] continued ... dug=dropped`
- 11: 화면 점검 `-ugSmoke -ugSmokeOut <폴더> [-ugSmokeStage 2] -savePath <파일>`. 샷: 시작 방, 굴 안, 강한 벽 앞, 뚫린 직후 공동 전경, 지역 이름 표시 순간, 지도(굴/공동), 상점, 일시정지, 2단계 복원. 예외는 잡아서 `[UgSmoke] FAIL exception ...` 뒤 `RESULT FAIL`로 종료하고, 전체 제한 시간(120초)을 넘겨도 FAIL로 끝냄
- `InputPathTests`는 `UgApp.Instance`(`Game`이 `UgGame`, `Ui`는 같음)로 옮기면 됨

## 구현 완료 (2026-12-20, g-gameplay, 커밋 2021a8b)
위 1차안대로 구현함. 컴파일, EditMode 63개, PlayMode 26개 통과. 빌드에서 `-ugSaveTest` PASS, `-ugAutoplay`가 드릴 구매까지 완주. 결과 보고는 `docs/discussions/012-m1-underground-gameplay-report.md`

**1차안과 다른 점·덧붙인 것**
- 세계 생성 함수: `UgLayout.Generate(BalanceData data, int seed = 0)` → `UgWorld`. 게임 없이 EditMode에서 돎(빌드에서 세계 생성을 포함한 게임 시작 전체가 약 65ms)
- `UgWorld`: `layout[x,y,z]`(광물 번호, 빈 칸 -1), `MineralAt(x,y,z)`, `TraceAt(x,y,z)`(흔적이 가리키는 광물, 없으면 null), `traceLevel`(2 진함 / 1 옅음), `kind[x,z]`(`UgColumn`: Solid, Zone, Wall, CavernAir, CavernRind, CavernPillar), `open`, `ground`/`ceil`(칸 높이), `floorCorner`/`ceilCorner`(메시 높이), `zone`, `startRoom`, `wallBand`, `cavern`(`RectInt`, x·z), `counterPosition`, `startSpawn`, `veins`(`UgVein{def, center, cells, inCavern}`), `paths`(약한 돌 길의 칸 목록), `Passable(x,z)`, `SoftColumn(x,z)`, `FloorAt`, `CeilAt`
- 검사 기준값은 `UgBalance.json`의 `underground`에 있음: `weakPaths`(갈래 수), `weakPathMinLength`, `traceRadius`, `wallDistance`, `startSize`, `digHeight`, `wall.thickness`, `softRadius`
- `game.World`(`UgWorld`), `game.Field`(`CaveRoom`), `game.Pieces`, `game.Passable(x,z)`, `game.ValidStand(position)`, `game.BuildMs`, `game.DataVersion`
- `UgSave.seed`가 있어 복원할 때 같은 시드로 세계를 만듦. `UgOptions.seed`를 주면 그 값이 우선함
- 판매대는 반경(`baseRadius` 3.5m) 안이면 방향과 관계없이 `Focus`가 잡힘. 시작 방은 방 전체가 범위임
- `Hooks.TeleportToCavern()`은 벽을 뚫고 공동 안으로 옮김. `StrongWallOpened`와 다음 프레임의 `AreaEntered`가 실제로 한 번씩 옴

**g-qa 요청 답변**
1. 위 `UgLayout.Generate` 사용. 내 쪽 테스트(`UgRulesTests`)도 시드 1~20으로 돌림
2. 반영함(위 목록)
3. 반영함. 저장 위치가 세계 밖, `Solid`, 깨지지 않은 덩어리 안, 천장 위·바닥 아래면 시작 방으로 보냄. 판 자리를 버린 복원(`DugRestored == false`)은 항상 시작 방이고, 강한 벽 발견·통과·공동 진입 시각과 공동 거점도 처음 상태로 돌아감(돈·도구·가방·구매 기록·플레이 시간은 유지)
4. 의도 맞음. `AreaEnteredAt >= 0`으로 복원되면 `AreaEntered`는 다시 오지 않음. 공동 거점은 복원 즉시 `Bases`에 있고 `active`. `BaseEntered`도 복원 직후 서 있는 거점에 대해서는 오지 않음(나갔다 들어오면 옴)
5. 봇 로그
   - `trip #N returnTime=…s returnDist=…m farthest=…m dug=…`(판매마다. `farthest`는 그 회차에 가장 가까운 거점에서 가장 멀어진 거리, `dug`는 누적 깬 덩어리 수)
   - `split #N outside=… mineWalk=… dig=… shop=… outsideRatio=…` 형식 유지. 뜻이 바뀜: `outside` = 거점과 캐는 곳 사이를 오가는 이동, `mineWalk` = 캐는 중의 짧은 이동
   - `timeline`, `stuck location=… pos=… money=… bag=…`, `frames <지역 id> …` 유지. 지역 id는 `first`, `cavern1`
   - 끝에 `end seed=… reason=드릴 구매|시간 초과|진행 불가(…)`
   - 추가: `wall found at=… dist=…m breaks=…`, `wall passed at=…`, `wall dig seconds=…`, `area entered …`, `bot planning calls=… maxMs=…`(봇 자신의 길 찾기 계산 시간. 프레임 수치에 섞여 있음)
6. `-ugSaveTest` 있음. 내보내기 두 번 동일 → 복원 뒤 판 자리·지도·상태 동일 → 돌 속 저장 위치 → 판 자리 머리 손상 → 새 게임 순서로 보고 `[UgSave] RESULT PASS|FAIL`, 종료 코드 0/1
7. `game.Field.ViewCount`(지금 만들어져 있는 덩어리 오브젝트 수), `game.Field.Chunks.Count`(전체). 시작 때 약 3,200 / 28,400. 공동의 드러난 면이 처음부터 만들어져 있어서 시작값이 큼
8. `Hooks.Dig(from, to)`는 조각 없이 덩어리를 없애고 지도(`MapCellChanged`, `MapVersion`)와 저장(`ExportDug`)에 반영됨. 받침을 잃은 덩어리도 소리 없이 함께 없어짐. `from`·`to`는 칸 좌표(`Vector3Int`의 x, z만 씀)이고 두 칸 높이로 팜

**주의**
- 봇·점검 인자(`-ugAutoplay`, `-ugSaveTest`)가 있으면 `GameBootstrap`에 붙은 `M0App`·`M1App`을 지움. `-ugSaveTest`는 `UgApp`도 지우고 혼자 돎. `-ugAutoplay`는 `UgGame`을 먼저 시작하므로 `UgApp`이 같은 인스턴스를 받게 됨
- `Shader` 전역 값 `_UgMode`가 1인 동안 `Game/GrayboxLit`을 쓰는 모든 오브젝트가 지하 조명으로 그려짐. `Shutdown()`에서 0으로 돌림
