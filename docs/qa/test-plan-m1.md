# M1 한 바퀴 테스트 계획

> 폐기됨(2026-12-20): 지하 세계 구조로 바뀜. 새 계획은 `test-plan-m1u.md`

작성: `g-qa` / 2026-12-16 / 근거: `docs/design/01-gdd.md`, `docs/tasks/005`·`006`
M0 테스트(`test-plan-m0.md`, `Assets/Tests/`)는 회귀 테스트로 계속 돌림. 진입점이 바뀌면 그에 맞춰 고침.

## 목적
- 마을 → 광산 → 귀환 → 판매 → 업그레이드 → 막힌 굴 통과 → 드릴 구매가 끊기지 않음
- 저장·불러오기로 상태가 정확히 이어짐(20분 넘는 빌드라 가장 중요)
- 성장 곡선 측정: 첫 업그레이드 2분 안, 간격 3~5분 이하, 드릴 20분 안팎, 이동 시간이 한 바퀴의 절반 이하

## 1. EditMode (순수 로직)
| ID | 항목 | 확인 내용 |
|---|---|---|
| E1-01 | 광산 구성 | 데이터의 광산 5개 이상. 단일 광산은 한 광물만, 혼합은 지정 광물만, 단계 혼합은 아래 단계 포함. 1단계 3종·2단계 2종 이상 |
| E1-02 | 광산 추가 | JSON에 광산 하나를 더하면 코드 수정 없이 생성됨 |
| E1-03 | 매장량 | 광산별 광물 덩어리 수가 한 바퀴(가방 최대 한도) 여러 번 분량 이상(회복 없음 기본값 기준) |
| E1-04 | 막힌 굴 | 막는 암벽 경도 = 2단계. 곡괭이 단계별 통과 가능 여부 |
| E1-05 | 성장 곡선 | 곡괭이 1~5단계 등급·값 단조 증가, 드릴 해금 조건 = 곡괭이 최종 근처, 단계마다 새로 깰 수 있는 광물 또는 갈 수 있는 곳이 생김 |
| E1-06 | 저장 왕복 | 상태 내보내기 → 복원 → 다시 내보내기 결과가 같음(돈, 단계, 광산별 캔 덩어리, 위치, 플레이 시간) |
| E1-07 | 저장 내구성 | 빈 파일·깨진 JSON·옛 버전 저장 → 예외 없이 새 게임 또는 안내. 데이터에서 사라진 광산 id가 저장에 있어도 무시 |
| E1-08 | 광맥 회복 설정 | 기본 꺼짐이면 시간이 지나도 그대로. 켜면 지정 시간 뒤 회복 |
| E1-09 | 데이터 검증 | M0 `M0QaRulesTests`의 데이터 검증을 M1 데이터로 확장(광산·세계 배치 참조 무결성) |

## 2. PlayMode (입력 주입)
| ID | 시나리오 | 기대 결과 |
|---|---|---|
| P1-01 | 기동 | 마을에서 시작. HUD(가방·돈·도구·조준점·방향 표식·위치 이름) |
| P1-02 | 달리기 | 달리기 키로 속도 증가. 메뉴 열림 중 무시 |
| P1-03 | 광산 출입 | 입구 범위에서 E → 어두워짐 → 광산 안. 나가기 → 입구 앞으로 복귀. 전환 시간 측정 |
| P1-04 | 전환 중 입력 | 전환 도중 E 연타·ESC·Tab·이동 → 이중 전환, 멈춤, 엉뚱한 위치 없음 |
| P1-05 | 캔 상태 유지 | 광산에서 덩어리 N개 캠 → 나감 → 다시 들어감 → 같은 덩어리가 없음. 바닥 조각 처리 방식 확인 |
| P1-06 | 지도 | Tab → 지도 열림(입력 차단·커서 해제) → Tab/ESC로 닫힘. 발견한 광산만 표시, 본 광물 표시 |
| P1-07 | 방향 표식 | 발견한 광산·마을 방향 표식이 실제 방향과 맞음 |
| P1-08 | 상점 | 마을에서 E → 곡괭이 5단계·가방·드릴 줄, 다음 단계 효과 표시. 재생성 버튼 없음(디버그 키로 이동) |
| P1-09 | 막힌 굴 | 낮은 등급 → 튕김·통과 불가. 등급 올린 뒤 → 뚫고 2단계 지역 진입 |
| P1-10 | 지형 | 지형 밖 추락, 절벽 끼임, 강 통과 처리. 높은 곳에서 떨어져도 진행 가능 |
| P1-11 | 저장·불러오기 | 진행 후 자동 저장 지점(마을 도착, 광산 출입) → 게임 다시 시작 → 상태 복원 |
| P1-12 | 처음부터 다시 | 일시정지 → 처음부터 다시 → 확인 → 초기 상태. 저장도 초기화 |
| P1-13 | 종료 시 저장 | 일시정지 → 게임 종료 → 다시 실행 → 이어짐 |
| P1-14 | M0 입력 경로 회귀 | `InputPathTests` 항목(E·ESC·커서·메뉴 중 입력 차단·마우스 버튼)을 마을·광산 양쪽에서 |
| P1-15 | 메뉴 겹침 | 지도 열린 채 상점 E, 일시정지 중 Tab, 전환 중 ESC 등 메뉴 조합 |

## 3. 봇 플레이 (빌드 `-m0Autoplay` 후속 인자)
- 1배속으로 처음부터 드릴 구매와 막힌 굴 통과까지. 구간별 시각(업그레이드마다, 막힌 굴 통과, 드릴), 이동 시간 비율, 판매 횟수 기록
- 30초 이상 진행 없음(위치·돈·가방 변화 없음) 구간 탐지 → 끼임 후보
- 다른 시드 또는 광산 선택 전략을 바꿔 2회 이상
- 봇 중간에 종료 → 재실행 → 이어서 진행되는지(저장 검증)

## 4. 성능
- 가장 넓은 광산, 바깥 지형 전체가 보이는 지점, 마을에서 평균·최악 프레임
- 대량 붕괴(드릴)를 넓은 광산에서
- 광산 출입 10회 반복 후 메모리·오브젝트 수 증가(누수)
- 화면 전환 시간

## 5. 빌드 플레이
- 기동, 로그 예외, 종료 후 재실행 이어하기
- 저장 파일 위치 확인. 사용자의 `build/play/` 사본과 저장 파일을 공유하는지 확인함. 공유하면 자동 실행이 사용자 저장을 덮어쓰므로, 자동 실행용 저장 경로 분리 인자를 `g-system`에 요청함
- 설정(PlayerPrefs)도 사용자 빌드와 같은 `unity.g-game.g-game`을 씀 → 자동 실행이 설정을 바꾸지 않는지 확인

## 6. 밸런스 측정 (`balance.md`)
| 항목 | 목표 |
|---|---|
| 첫 업그레이드 | 2분 안 |
| 업그레이드 간격 | 3~5분 이하 |
| 드릴 구매 | 20분 안팎(사람) |
| 이동 시간 비율 | 한 바퀴의 절반 이하 |
| 막힌 굴 통과 시점 | 기록 |

## 테스트 훅 (005 초안 기준)
| 용도 | API |
|---|---|
| 시작·이어하기·정리 | `M1Game.StartGame(new M1Options { seed, balanceJson, save })`, `game.Shutdown()` |
| 위치·전환 | `game.Location`(kind, mineId, name), `LocationChanged`, `EnterMine(id)`, `ExitMine()`, `ScreenFader.IsTransitioning`(g-system) |
| 광산 | `game.Mines`(entrance, discovered, seen, oreLeft/Total), `MineDiscovered`, `MineInfoChanged`, `Hooks.Room(mineId)`, `Hooks.PlugRoom`, `CaveRoom.ExportRemoved()` |
| 상호작용 | `game.Focus`(kind, id, prompt), `InteractRequested`, `AtShop`, `ShopExited` |
| 저장 | `game.ExportState()` → `M1Save`, `save.dataVersion` |
| 시간 | `game.PlayTime`, `game.Purchases`, `game.PlugOpenedAt`, `PlayClock`(g-system) |
| 조작 | `Hooks.SetMoney/SetToolTier/SetBagTier/Strike/StrikeAimed/CollectAll/RegenerateMine/TeleportToEntrance/TeleportToVillage` |
| 순수 로직 | `MineLayout`, `TerrainShape`, `MiningRules`, `Bag`, `Progression`, `SupportSolver` |
| 봇 | `-m1Autoplay -m1Speed <배속> -m1Shots <폴더> -m1Limit <초>`, 로그 `[M1Auto]` |

- 저장: 기본 `~/Library/Application Support/g-game/g-game/save.json`(에디터 PlayMode도 같은 경로를 씀 → 사용자 저장과 공유됨). 테스트는 부트 전에 `SaveStore.FilePath`를 `docs/qa/results/save/` 아래로 바꾸거나 `SaveStore.EnabledOverride = false`. 빌드 자동 실행은 `-m1Autoplay`/`-m1Smoke`만 주면 저장을 읽지도 쓰지도 않음. 저장 검증 실행은 `-savePath <QA 전용 파일>`
- 저장 검증 추가: 쓰기는 `.tmp` 후 교체 → 쓰는 도중 강제 종료해도 이전 저장이 남는지(P1-13 확장)
- 관심 지점 `game.Sites`(kind Village/Mine/Plug, tierLabel, seen 이름), `TownEntered`, `PlugOpened`, `WorldBounds`, `HeightAt(x,z)`. `UpgradeOffer.changes/unlocks`(string[]), `maxTier`, `Hooks.RegenerateCurrentMine()`
- BUG-001·002: M1에서 메뉴·전환 중 조준점·안내·나침반 숨김, 상점 변화 항목 한 줄씩으로 반영 예정 → M1 빌드에서 확인 후 상태 갱신
- 추가 요청(저장 경로 분리, 봇 시간 배분·끼임 로그, 저장 결정론, BUG-003): `docs/discussions/005-m1-interfaces.md` "요청·답변"
- 규칙 변화: 등급 1~5, 광석 경도 1·4, 사이 암반 경도 2·3·5. E1-05는 "곡괭이 단계마다 새로 깨지는 암반·광석이 하나씩"으로 검사
- 숨은 덩어리는 오브젝트가 없음 → 덩어리 검사는 오브젝트가 아니라 `Chunk` 데이터로 함. 드러날 때 생성이 늦거나 빠지는지(구멍 너머가 비어 보임) 스크린샷으로 확인
- 전환이 즉시 일어나므로 P1-04(전환 중 입력)는 `ScreenFader` 어두워지는 0.25초 구간을 노림

## 진행 순서
1. `005-m1-interfaces.md`가 나오면 훅 요청을 그 문서에 적음
2. 컴파일 통과 후 EditMode, M0 회귀
3. 빌드 → 봇·저장·성능·입력 경로
