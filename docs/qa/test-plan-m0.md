# M0 회색 박스 테스트 계획

작성: `g-qa` / 2026-12-16 / 근거: `docs/design/01-gdd.md` 4판, `docs/tasks/003`·`004`

## 목적
- 처음부터 드릴 구매까지 막힘 없이 진행되는지 확인함
- 사용자가 확인할 "캐는 손맛과 업그레이드 체감"을 가리는 버그(튕김이 안 보임, 업그레이드 효과가 안 느껴짐, 조작 끊김)를 먼저 걸러냄
- 한 판 길이, 첫 업그레이드 시점, 드릴 구매 시점, 대량 붕괴 시 프레임을 측정함

## 범위 밖
바깥 세계, 동굴 전환, 막힌 굴, 적, 저장, 아트, 소리 (M0 범위 밖)

## 1. EditMode (순수 로직)
| ID | 항목 | 확인 내용 |
|---|---|---|
| E-01 | 경도 판정 | 등급 < 경도 → 튕김(내구도 불변), 등급 = 경도 → 깨짐, 등급 > 경도 → 깨짐 |
| E-02 | 내구도 | 타격 횟수 × 피해 ≥ 내구도에서 정확히 깨짐. 상위 단계 도구가 더 적은 타격으로 깸 |
| E-03 | 가방 무게 | 한도 이하만 담김. 한도를 넘기는 광석 하나는 통째로 거부(부분 담기 없음). 무게 0·음수 데이터 거부 |
| E-04 | 가방 경계 | 정확히 한도와 같아지는 광석은 담김. 업그레이드 후 한도 증가, 기존 내용 유지 |
| E-05 | 판매 금액 | 합계 = Σ(값 × 개수). 판매 후 가방 0, 돈 증가. 빈 가방 판매 시 돈 변화 없음·예외 없음 |
| E-06 | 구매 | 돈 부족 시 거부·돈 불변. 구매 시 정확히 값만큼 차감. 최고 단계 이후 구매 불가 |
| E-07 | 도구 해금 | 곡괭이 3단계 전에는 드릴 구매 불가(이유: 해금 조건 미달), 3단계 도달 즉시 가능 |
| E-08 | 연쇄 붕괴 | 받침 없는 덩어리만 무너짐. 다른 경로로 받쳐진 덩어리는 남음. 바닥 덩어리는 무너지지 않음 |
| E-09 | 데이터 | `Assets/Data/`의 광물·도구·가방 데이터가 모두 로드되고 필수 값(경도, 내구도, 값, 무게>0)이 유효함. 단계·해금 참조가 끊기지 않음 |
| E-10 | 데이터 확장 | 광물 하나를 테스트용으로 추가해도 코드 수정 없이 판정·판매에 반영됨 |

## 2. PlayMode 시나리오 (실제 씬 + 입력 주입)
입력은 Input System 테스트 기능(`InputTestFixture`)으로 키보드·마우스를 주입함. 구간마다 스크린샷을 `docs/qa/results/shots/`에 남기고 직접 확인함.

| ID | 시나리오 | 기대 결과 |
|---|---|---|
| P-01 | 기동 | 부트 씬 로드 후 3초 안에 동굴 방 안에서 시작. 예외 0. 커서 잠김. HUD(가방·돈·도구·조준점) 보임 |
| P-02 | 이동·시점 | WASD로 이동, 마우스로 시점 회전, 점프. 벽·바닥 통과 없음. 방 밖으로 떨어지지 않음 |
| P-03 | 1단계 채굴 | 1단계 광물 조준 → 좌클릭 반복 → 깨짐 → 파편 낙하 → 광석 조각 생성 → 접근 시 흡수 → 가방 무게 증가, 실루엣 차오름 |
| P-04 | 튕김 | 시작 곡괭이로 2단계 광물 타격 → 깨지지 않음, 내구도 불변, 튕김 반응 표시. 조준 표시가 "못 깸"을 알림 |
| P-05 | 가방 가득 | 한도까지 채움 → 가득 참 표시. 추가 광석은 흡수되지 않고 바닥에 남음 |
| P-06 | 판매 | 판매대 접근 → E → 화면 열림, 커서 해제, 이동 멈춤 → 전부 팔기 → 돈 증가, 가방 0 → 닫기 → 즉시 조작 복귀, 커서 다시 잠김 |
| P-07 | 판매대 밖 E | 판매대에서 멀리서 E → 아무 일 없음 |
| P-08 | 업그레이드 | 곡괭이 2단계 구매 → HUD 도구 표시 갱신 → 같은 광물 깨는 타격 수 감소 |
| P-09 | 구매 불가 이유 | 돈 부족 항목·해금 미달 항목(드릴)에 이유 표시. 눌러도 돈 변화 없음 |
| P-10 | 2단계 깨짐 | 곡괭이 단계를 올린 뒤 P-04의 2단계 광물이 깨짐 |
| P-11 | 드릴 | 곡괭이 3단계 → 드릴 진열·구매 → 누르고 있으면 연속으로 깎임, 한 번에 여러 덩어리 |
| P-12 | 연쇄 붕괴 | 받침 덩어리를 깸 → 받침 밖(`overhangLimit` 초과) 덩어리 함께 무너짐 → 조각 생성. 현재 등급으로 못 깨는 덩어리는 의도대로 제자리에 남음(001 규칙). 그 외 떠 있는 덩어리 없음 |
| P-13 | 가방 업그레이드 | 한도 증가 → 실루엣 비율 즉시 재계산 |
| P-14 | 재생성 | 방을 다 캔 뒤 재생성 수단 → 광맥 복구. 플레이어가 덩어리 안에 끼지 않음 |
| P-15 | 일시정지 | ESC → 일시정지, 시간 정지, 입력 무시 → 재개 시 정상. 판매대 열린 상태에서 ESC 동작 확인 |
| P-16 | 감도 | 감도 변경이 즉시 시점 회전량에 반영 |
| P-17 | 입력 교차 | 판매대 화면에서 좌클릭이 채굴로 새지 않음. 일시정지 중 E·좌클릭 무시 |

## 3. 봇 플레이 (끝까지 돌리기)
- 상태 훅으로 가장 가까운 "깰 수 있는" 덩어리를 찾아 바라보고 치고, 가방이 차면 판매대로 가서 팔고, 살 수 있는 업그레이드 중 우선순위(곡괭이 → 가방 → 드릴)로 삼
- 시간 배속(×4~×10)으로 드릴 구매까지 진행. 제한 시간(게임 시간 20분) 안에 못 끝나면 진행 불가로 판정
- 수집: 예외·에러 로그, 30초 이상 진행 없음(돈·가방·단계 변화 없음) 구간, 첫 업그레이드 시각, 드릴 구매 시각, 판매 횟수
- 시드 고정이 가능하면 같은 시드로 3회 반복해 결과 편차를 봄

## 4. 성능
- 대량 붕괴: 드릴로 벽 한쪽을 연속 붕괴시키며 프레임 시간 측정(평균, 최악, 1% low). 기준(잠정): 평균 16.7ms 이하, 최악 50ms 이하
- 바닥 광석 조각 수: 가방 가득 상태에서 조각을 200·500·1000개 쌓아 프레임 측정. 조각이 무한히 쌓이는지 확인
- 재생성 반복 10회 후 오브젝트 수·메모리 증가 여부(누수)
- 결과는 `docs/qa/balance.md`에 기록

## 5. 빌드 플레이
- `build/mac/g-game.app`을 `-batchmode` 없이 실행(소리 끔). 자기 PID만 종료
- 기동 → 일정 시간 생존 → `~/Library/Logs/<회사>/<제품>/Player.log` 예외 수집
- 창 크기 변경, 포커스 잃었다 돌아올 때 커서 잠금 상태 확인(runInBackground=true)
- ESC → 종료 메뉴로 정상 종료되는지

## 6. 밸런스 측정 (`docs/qa/balance.md`)
| 항목 | 목표(003) |
|---|---|
| 첫 업그레이드 시점 | 1~2분 |
| 드릴 구매 시점 | 5~10분 |
| 가방 한 번 채우는 시간 | 기록만 |
| 단계별 같은 광물 깨는 타격 수 | 업그레이드마다 체감될 만큼 감소 |

## 테스트 훅 (001 답변 기준)
요청: `docs/discussions/003-qa-test-hooks.md`. 답변: `docs/discussions/001-m0-interfaces.md` "QA 테스트 훅"

| 용도 | API |
|---|---|
| 시작·정리 | 빈 씬에서 `M0Game.StartGame(new M0Options { seed })`, 끝에 `game.Shutdown()` |
| 상태 | `game.Bag.Weight/Capacity/Fill01/Counts/SellValue`, `game.Progress.Money/CurrentTool/OwnedTier/BagTier`, `game.Aim`, `game.AtCounter` |
| 덩어리 | `game.Room.Chunks`(`mineral.hardness`, `durability`, `IsBroken`), `game.Room.MineralChunksLeft` |
| 이벤트 | `game.ChunkHit`(`HitResult.Bounce/Damage/Break`), `game.Collapsed`, `game.PickupRejected`, `game.CounterOpenRequested` |
| 조각 | `game.Pieces.ActiveCount`, `game.Debug.CollectAll()` |
| 조작 | `game.Debug.SetMoney/SetToolTier/SetBagTier/Strike(chunk)`, `game.RegenerateRoom()`, `game.SellAll()`, `game.TryPurchase(id)`, `game.GetOffers()` |
| 플레이어 | `game.Player.Position/Yaw/Pitch/Teleport()`, `game.CounterPosition`, `game.Balance.room.counterRadius` |
| 순수 로직(EditMode) | `MiningRules`, `Bag`, `Progression`, `SupportSolver`, `RoomLayout` |
| 배속 | `GameTime.NormalScale = 4f` (`Time.timeScale` 직접 변경 금지: 메뉴 여닫을 때 1로 되돌아감) |
| 프레임 | `FrameStats.Reset()` 후 `AverageFrameMs`, `WorstFrameMsSinceReset`, `FrameCount`. 부트스트랩이 있어야 갱신됨 → 성능 측정은 부트 씬 로드로 함 |
| 화면 | `GameUi.Instance.IsShopOpen/IsPaused`, `Hud.BagRatio/BagFull/Money/ToolLabel/Aim`, `Shop.Entries/LastMessage`, `UiFocus.IsAnyOpen` |
| 버튼 | `Shop.Press("Button_SellAll" / "Button_Buy_<id>" / 재생성·닫기)`, `Pause.Press(...)`, `Pause.SetSensitivity(v)`. 비활성이면 false |
| 커서 | 테스트에서 커서 영향 끄기: `UiFocus.ControlsCursor = false` |
| 빌드 로그 | `~/Library/Logs/g-game/g-game/Player.log` 또는 `-logFile <경로>` |

- 시드가 같아도 물리 낙하 결과는 다를 수 있음 → 봇 반복 비교는 방 구성까지만 같다고 보고, 시간 측정은 편차로 기록
- `g-gameplay`의 기본 EditMode 테스트는 `Scripts/Gameplay/Tests/`에 있음. QA 테스트(`Assets/Tests/`)는 그것과 겹치지 않게 경계값·데이터 검증·확장성(E-03, E-04, E-06, E-09, E-10) 위주로 씀
- 확인할 점: `SellAll()`이 판매대 밖에서도 동작함(설계상 의도). UI에서 범위 밖 판매가 불가능한지만 PlayMode로 확인함(P-07)
- 확인할 점: 타격 멈춤이 `timeScale`을 바꾸므로 배속 봇 실행 중 배속이 1로 돌아가지 않는지 확인함(`GameTime.NormalScale` 유지)
- 확인할 점: 플레이 세션 시작 시 `NormalScale`이 1로 초기화되므로 배속은 `StartGame` 이후에 걸어야 함
- 확인할 점: 일시정지 중 판매대 열기 요청, 판매대 열린 중 ESC 처리 순서(P-15, P-17)
- 자동 시나리오 인자(`-qaAutoplay`)는 M0에서 없음 → 빌드 플레이는 기동·생존·로그·종료 점검까지만 하고, 조작 시나리오는 PlayMode로 함

## 진행 순서
1. 001 인터페이스 문서가 나오면 EditMode 테스트 초안 작성
2. 컴파일 통과 커밋이 나오면 EditMode 실행, P-01~P-06 먼저
3. 빌드가 나오면 빌드 플레이 + 나머지 PlayMode + 봇 + 성능
4. 결과를 `bugs.md`·`feedback.md`·`balance.md`에 기록하고 `g-director`에 보고
