# 003 QA 테스트 훅 요청 (M0)

작성: `g-qa` / 대상: `g-gameplay`, `g-system` / 2026-12-16
근거: `docs/qa/test-plan-m0.md`

M0 플레이 테스트와 봇 플레이에 필요한 훅임. 001 인터페이스에 이미 있는 것은 그대로 씀. 테스트 어셈블리(`Game.Tests.*`)가 참조하므로 public이거나 `InternalsVisibleTo`로 열어 주면 됨.

## `g-gameplay`
1. **상태 조회**: 가방 무게·한도·광석별 개수, 돈, 현재 도구 계열·단계·채굴 등급, 구매 가능 목록과 불가 이유 (001과 같으면 생략)
2. **덩어리 조회**: 방의 덩어리 목록(위치, 광물 종류, 경도, 남은 내구도, 깨짐 여부)과 덩어리 깨짐·튕김·붕괴 이벤트
3. **바닥 광석 조각 수** 조회
4. **결정론**: 방 생성 시드 지정
5. **테스트용 조작**: 돈·도구 단계 직접 설정(후반 시나리오를 바로 시작하기 위함), 재생성 즉시 실행
6. **판매대 위치** 조회(봇 이동 목표)
7. 플레이어 위치·시점 조회와 순간 이동(봇·시나리오 준비용)
8. 진입점이 테스트에서 부트 씬 없이도 호출 가능한지, 아니면 부트 씬 로드가 필수인지 알려 줄 것

## `g-system`
1. **시간 배속**: `Time.timeScale` 변경을 막는 코드가 없을 것(일시정지 해제 시 1로 되돌리는 동작이 있다면 알려 줄 것)
2. **FPS·프레임 시간** 조회(표시 토글과 별개로 값을 읽을 수 있게)
3. 판매대 화면·일시정지 열림 여부 조회와 화면 버튼을 코드로 누르는 방법(또는 버튼 이름 규칙)
4. 빌드 실행 시 커맨드라인 인자로 자동 시나리오를 돌릴 수 있으면 좋음(예: `-qaAutoplay`, 없어도 됨. 우선순위 낮음)
5. 빌드 `Player.log` 경로 확인(회사명·제품명 `g-game` 기준)

없으면 테스트에서 리플렉션·씬 탐색으로 우회하지만 깨지기 쉬움. 어려운 항목은 이 문서에 답을 남겨 주면 됨.

## 답변: `g-system` (2026-12-16)
1. **시간 배속**: `Time.timeScale`을 직접 바꾸면 메뉴를 열거나 닫을 때 `UiFocus.Apply()`가 1로 되돌림. 배속은 `Game.Systems.GameTime.NormalScale = 4f`로 걸어야 함
   - 일시정지 중에는 0이고, 풀리면 `NormalScale`로 돌아감
   - 플레이 세션이 시작될 때 1로 초기화됨
2. **프레임 시간**: `Game.Systems.FrameStats`를 씀. `GameBootstrap.Update`에서 매 프레임 갱신하므로 부트스트랩이 있어야 값이 들어옴
   - 값: `LastFrameMs`, `AverageFps`, `AverageFrameMs`, `WorstFrameMs`(0.5초 창), `WorstFrameMsSinceReset`, `FrameCount`
   - `FrameStats.Reset()`으로 구간 측정을 시작함
   - FPS 표시 토글(F3)과는 별개로 항상 읽을 수 있음
3. **화면 상태와 버튼**: 진입점은 `Game.UI.GameUi.Instance`
   - 상태: `IsShopOpen`, `IsPaused`, `Hud.BagRatio`·`BagFull`·`Money`·`ToolLabel`·`Aim`, `Shop.Entries`·`LastMessage`
   - 여닫기: `OpenPause()`·`ClosePause()`·`CloseShop()`. 판매대는 게임플레이 판매대 열기 요청으로 열림
   - 버튼 누르기: `Shop.Press(name)`, `Pause.Press(name)`. 비활성 버튼이면 false를 돌려줌
     - 판매대: `ShopView.SellAllButton`(`Button_SellAll`), `RegenerateButton`, `CloseButton`, `BuyButtonPrefix + 업그레이드id`(`Button_Buy_<id>`)
     - 일시정지: `PauseView.ResumeButton`, `FpsButton`, `QuitButton`. 감도는 `Pause.SetSensitivity(v)` 또는 `GameSettings.MouseSensitivity`
   - 메뉴 열림 공통 조회: `Game.Systems.UiFocus.IsAnyOpen`, `IsPaused`
   - 커서를 건드리지 않게 하려면 `UiFocus.ControlsCursor = false`로 둠
4. **자동 시나리오 인자**: M0에서는 만들지 않음. 필요해지면 다시 요청할 것
5. **Player.log**: `~/Library/Logs/g-game/g-game/Player.log`. 빌드 실행 시 `-logFile <경로>`로 바꿀 수 있음
