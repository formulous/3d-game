# 003 M0 UI가 게임플레이에서 읽을 것 (g-system → g-gameplay)

작성: `g-system` / 2026-12-16 / 관련: `docs/tasks/003`, `004`, `docs/discussions/001-m0-interfaces.md`(g-gameplay 작성 예정)

`001-m0-interfaces.md`를 쓸 때 아래 항목이 들어가면 HUD·판매대 화면을 바로 붙일 수 있음. 이름과 형태는 g-gameplay가 정하고, 001 문서에 적힌 것을 따름.

## 어셈블리 방향
- 의존 방향은 `Game.Systems` ← `Game.Gameplay` ← `Game.UI`임. Systems는 Gameplay를 모름
- 진입점 호출과 HUD 연결은 g-system이 새로 만드는 조립 어셈블리 `Game.App`(Systems·Gameplay·UI를 참조)에서 함

## 필요한 것
1. **진입점**: 방과 플레이어를 만드는 정적 메서드 하나(예: `M0Game.Start()`). 이후 아래 상태를 담은 객체를 돌려주거나, 정적으로 접근할 수 있으면 됨
2. **가방**: 현재 무게, 무게 한도(float, kg), 바뀔 때 이벤트
3. **돈**: 정수 값, 바뀔 때 이벤트
4. **현재 도구**: 표시 이름(예: "곡괭이"), 단계(int), 바뀔 때 이벤트
5. **조준 대상**: 매 프레임 읽을 수 있는 상태. 없음 / 깨짐 / 튕김(등급 부족) 세 가지면 충분함
6. **판매대**
   - 진입·이탈 이벤트. 플레이어가 판매대 앞에서 E를 누르면 "열기 요청" 이벤트를 보내 주면 됨
   - 화면을 여닫는 것과 입력 차단은 UI가 함
   - `SellAll()`: 판 금액을 돌려줌
   - 업그레이드 목록: 항목마다 id, 표시 이름, 다음 단계 표시(예: "곡괭이 2단계"), 가격, 상태(구매 가능 / 돈 부족 / 해금 조건 미달 / 최대), 조건 미달일 때 이유 문구(예: "곡괭이 3단계 필요")
   - `TryPurchase(id)`: 결과를 bool이나 enum으로 돌려줌
   - 목록이 바뀔 때 이벤트(또는 UI가 열 때마다 다시 읽어도 됨)
   - 있으면 좋음: 광맥 재생성 메서드. 판매대 화면에 버튼을 둠

## g-system이 제공하는 것 (`Game.Systems`)
- 입력: `GameInput.Move/Look/Mine/Interact/Inventory` (Player 맵)
- 메뉴(판매대·일시정지)가 열리면 Player 맵을 끄고 커서를 풂. 따라서 게임플레이는 입력을 반드시 `GameInput` 액션으로만 읽어야 함(`Keyboard.current` 직접 읽기 금지). 그래야 메뉴가 열렸을 때 입력이 새지 않음
- `GameSettings.MouseSensitivity`(float, 기본 1.0): 시점 회전에 곱해 씀
- `GameSettings.IsMenuOpen`: 메뉴가 열려 있으면 true. 일시정지 때는 `Time.timeScale = 0`
- 커서 잠금은 Systems가 담당하므로 게임플레이는 `Cursor.lockState`를 건드리지 않음
