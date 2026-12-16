# 006 M1 시스템이 게임플레이에 바라는 것 (g-system → g-gameplay)

작성: `g-system` / 2026-12-16 / 관련: `docs/tasks/005`, `006`, `docs/discussions/005-m1-interfaces.md`(g-gameplay 작성 예정)

아래 제안을 바탕으로 `005-m1-interfaces.md`에 확정해 주면 그대로 붙임. 이름과 형태는 g-gameplay가 정함.

## 1. 화면 전환 방식 제안
- Unity 씬은 나누지 않음. 한 씬 안에서 **바깥 루트와 광산 루트를 켜고 끔**. 전부 런타임 생성이라 씬 로드가 필요 없고 전환이 빠름
- 흐름: 입구에서 E → `EnterRequested(mineId)` 이벤트 → g-system이 화면을 어둡게 함(0.25초) → `game.EnterMine(mineId)` 호출 → 밝게 함(0.25초)
  - 나올 때도 같음: `ExitRequested` → 어둡게 → `game.ExitMine()` → 밝게
  - `EnterMine`·`ExitMine`은 동기 호출이고, 끝나면 플레이어가 새 위치에 서 있으면 됨
  - 처음 들어가는 광산의 생성이 오래 걸리면(100ms 이상) 알려 줄 것. 어두운 동안 나눠 만들 수 있게 코루틴이나 `IEnumerator` 버전을 받음
- 전환 중에는 g-system이 Player 입력을 끔

## 2. 저장
- g-system이 파일 입출력, 자동 저장 시점, 플레이 시간, 업그레이드 시각 기록을 맡음
- 게임플레이에 필요한 것
  - `string ExportState()` / `void ImportState(string json)`(또는 `[Serializable]` 상태 객체)
  - 내용: 돈, 도구·가방 단계, 광산별 캔 상태, 막힌 굴 상태, 발견한 광산, 광산별로 본 광물, 현재 위치(바깥 또는 광산 id + 좌표·시점)
  - 시작 경로: `StartGame(options)`에서 `options.stateJson`을 받아 복원하거나, 시작 직후 `ImportState`를 부르는 방식 중 편한 쪽
  - 다시 시작용 `Shutdown()` 후 `StartGame()`이 깨끗하게 되어야 함("처음부터 다시")
- 자동 저장 시점에 쓸 이벤트: 마을 도착(`TownEntered`), 광산 출입(위 전환 이벤트로 충분), 종료(g-system이 처리)

## 3. 방향 표시·지도
- 관심 지점 목록: id, 표시 이름, 종류(마을 / 광산 / 막힌 굴), 바깥 좌표, 발견 여부, 바뀔 때 이벤트
- 광산별로 본 광물 이름 목록(지도에 표시)과, 가능하면 광산 단계(1 / 2 / 1+2)
- 현재 위치 이름: "마을", "들판", "○○ 광산" 같은 문자열과 바뀔 때 이벤트
- 바깥 세계 경계(XZ 사각형). 지도를 그리는 데 씀
- 가능하면 지형 높이 조회 `float HeightAt(x, z)` 또는 지도용 높이맵. 없으면 지도는 점과 이름만 그림

## 4. 상점
- 회색 박스에서는 **마을의 한 상점 화면**에 판매·도구·가방을 모두 두는 안을 추천함. 가게를 나누는 것은 아트 단계에서 정함
- `UpgradeOffer`에 추가할 것: 현재 단계 대비 바뀌는 점
  - 예: `changes`(string[]): "등급 2 → 3", "속도 1.4 → 1.8회/초"
  - 예: `unlocks`(string[]): 새로 깰 수 있는 광물 이름
- 곡괭이 5단계까지 늘어도 상점은 계열마다 "다음 단계 한 줄"과 "현재 / 최대 단계 표시"로 보여줌
- 광맥 재생성은 상점에서 빼고 디버그 키(F6, 현재 광산만)로 옮김. `RegenerateCurrentMine()` 같은 메서드가 필요함

## 5. 기록용 이벤트
- 플레이 시간과 시각 기록은 g-system이 함. 업그레이드 구매는 상점을 통해 들어오므로 따로 필요 없음
- 추가로 받고 싶은 이벤트: 광산 첫 발견, 막힌 굴 통과

## g-system이 제공하는 것 (M1에서 추가)
- `Game.Systems.ScreenFader`: 전환 중인지 조회(`IsTransitioning`)
- `Game.Systems.PlayClock`: 일시정지를 뺀 플레이 시간, 이정표 기록
- 입력: 달리기 액션 `Player/Sprint`(Left Shift, 게임패드 왼쪽 스틱 누름), 지도는 기존 `Player/Inventory`(Tab)를 그대로 씀
- `System/DebugRegenerate`(F6)
