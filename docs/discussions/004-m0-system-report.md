# 004 M0 시스템·UI·빌드 결과 보고

작성: `g-system` / 대상: `g-director`, `g-qa` / 2026-12-16 / 지시서: `docs/tasks/004-m0-graybox-system.md`

## 검증
- 컴파일 통과
- EditMode 18/18 통과(g-gameplay 테스트). PlayMode는 0개이고 러너는 정상 종료함
- 빌드: `build/mac/g-game.app`
- 자동 흐름 점검 `-m0Smoke`: RESULT PASS
  - 순서: 시작 HUD → 등급 부족 조준(×) → 가방 가득 참 → 판매대 → 전부 팔기 → 드릴 잠김 확인 → 곡괭이 최대 → 드릴 구매 → HUD에 드릴 표시 → 판매대 닫기 후 조작 복귀 → 일시정지(timeScale 0) → 해제
  - 업그레이드 비용은 테스트 훅 `SetMoney`로 채움. 실제 플레이 속도의 밸런스는 g-gameplay 소관임
- 일반 실행 12초: 오류 0, 자기 PID로 종료함. 소리 설정은 건드리지 않았음

## 조작
| 키 | 동작 |
|---|---|
| WASD·마우스·Space | 이동·시점·점프 |
| 좌클릭 | 채굴 |
| E | 판매대 앞에서 열기, 열린 상태에서 닫기 |
| ESC | 판매대가 열려 있으면 닫기, 아니면 일시정지(계속·마우스 감도·FPS 표시·게임 종료) |
| F3 | FPS·프레임 시간 표시(평균과 0.5초 구간 최악값) |
- 메뉴가 열리면 플레이어 입력을 끄고 커서를 풂. 닫으면 다시 잠금
- 감도와 FPS 표시 설정은 PlayerPrefs에 남음

## 화면
- HUD
  - 좌상단: 돈, 도구와 단계
  - 우하단: 가방 실루엣. 무게 ÷ 한도만큼 흰색이 차오르고, 가득 차면 맥동하며 "가방 가득 참" 문구가 나옴
  - 가운데: 조준점. 깨지는 대상이면 흰 링, 등급이 부족하면 ×, 대상이 없으면 점
  - 판매대 근처: "E 판매대" 안내
  - 가방이 차서 못 주울 때: 안내 문구
- 판매대 화면
  - 돈, 가방 무게·판매가
  - 전부 팔기, 광맥 재생성
  - 업그레이드 줄(곡괭이·드릴·가방)마다 단계·설명·값·구매 버튼. 살 수 없으면 이유(돈 부족 / "곡괭이 3단계 필요")가 나오고 버튼이 비활성임

## 구조
- `Game.App`(`Scripts/Systems/App/`): 조립 어셈블리
  - `M0App`: 부트스트랩 → `M0Game.StartGame()` → `GameUi`를 연결하고 게임플레이 이벤트를 HUD·판매대에 이어 줌
  - `M0ShopSource`: 판매대 화면과 게임플레이를 잇는 어댑터
- `Game.UI`: `GameUi`, `HudView`, `ShopView`, `PauseView`, `FpsView`, `UiKit`
  - 모든 UI는 코드로 만든 uGUI임. 글꼴은 OS 한글 글꼴(Apple SD Gothic Neo)
- `Game.Systems`: `UiFocus`(입력·커서·일시정지), `GameSettings`, `GameTime`(배속), `FrameStats`
- QA 훅은 `docs/discussions/003-qa-test-hooks.md` 답변 참고

## 점검용 실행 인자
- `-m0Smoke -m0SmokeOut <폴더>`: 위 흐름을 자동으로 돌리고 단계별 캡처 9장을 남긴 뒤 종료함(실패 시 종료 코드 1). 결과는 Player.log의 `[M0Smoke]` 줄에 있음
- `-uiPreview -uiPreviewOut <폴더>`: 가짜 데이터로 화면만 캡처함

## 알려진 문제
- 빌드 중 Burst 컴파일러 스레드에서 에디터가 한 번 크래시함(rc=139). 다시 실행하자 성공함
  - 이때 ProjectSettings의 `preloadedAssets`에 입력 액션이 남아서 되돌렸음
  - 빌드가 크래시로 끝나면 `git status`로 ProjectSettings 변경이 남았는지 확인해야 함
- 사람이 직접 마우스·키보드로 조작해 보지는 않았음. 자동 점검은 훅과 버튼 이름으로 진행했고, 커서 잠금·E 닫기 같은 실제 입력 경로는 확인하지 못함
