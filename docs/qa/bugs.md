# 버그 목록

심각도: 치명 / 높음 / 보통 / 낮음. 상태: 열림 / 수정됨 / 확인됨

| ID | 제목 | 심각도 | 담당 | 상태 |
|---|---|---|---|---|
| BUG-001 | 판매대·일시정지 화면 위에 조준점이 그대로 보임 | 낮음 | g-system | 확인됨 |
| BUG-002 | 판매대 드릴 설명이 "한 / 번에 5덩어리"로 끊겨 두 줄이 됨 | 낮음 | g-system | 확인됨 |
| BUG-003 | 프레임이 아주 높으면(수직동기 꺼짐, 약 2000fps 이상) 점프가 안 됨 | 낮음 | g-gameplay | 확인됨 |
| BUG-004 | 광산 안에서 저장한 뒤 그 광산 id가 데이터에서 사라지면 세계 밖 허공에서 끝없이 떨어짐 | 보통 | g-gameplay | 확인됨 |
| BUG-005 | 나침반 가장자리에 시야 밖 표식 여러 개가 같은 자리에 겹쳐 이름·거리가 뭉개짐 | 낮음 | g-system | 열림 |
| BUG-006 | 가방 무게 표기가 HUD(소수 둘째 자리, "kg" 붙임)와 판매대(첫째 자리, " kg" 띄움)에서 다름 | 낮음 | g-system | 확인됨 |
| BUG-007 | 시작 방(지하 30m)에서 HUD 깊이가 "지하 29m"로 보임 | 낮음 | g-system | 확인됨 |
| BUG-009 | (봇) 심장석을 캔 뒤 엔딩 화면에서 봇이 끝나지 않음(`heartstone mined`·`end reason=심장석` 줄 없이 프로세스가 남음) | 보통 | g-gameplay·g-system | 확인됨 |
| BUG-008 | (봇) 틈새 빛을 보고도 벽으로 가지 않고, 공동에 들어간 뒤 첫 굴로 돌아가 공동 거점 전용 장비를 오래 안 삼 → P1 측정 불가 | 높음 | g-gameplay | 수정됨(0467d4e) |

## 상세

### BUG-001 판매대·일시정지 화면 위에 조준점이 그대로 보임
- 심각도: 낮음 / 담당: `g-system` / 빌드: 191084b(코드 = 5da6468)
- 재현: 등급이 부족한 덩어리를 조준한 채 판매대를 엶(또는 ESC 일시정지)
- 기대: 메뉴가 열려 있는 동안 조준점 숨김
- 실제: 판매대 패널 한가운데 "×"가, 일시정지 화면 감도 슬라이더 밑에 링이 겹쳐 보임
- 증거: `docs/qa/results/build/smoke/shots/04-shop.png`, `09-pause.png`
- 원인 추정: `M0App.Update`가 메뉴 열림과 관계없이 `Hud.SetAim`을 호출함. HUD 캔버스가 메뉴 아래 순서지만 메뉴 배경이 반투명이라 비침
- 수정 확인(M1 빌드 88836b5): 상점·지도·일시정지 캡처에서 조준점 없음(`docs/qa/results/build/m1smoke1/shots/04~08`) → **확인됨**

### BUG-002 판매대 드릴 설명 줄바꿈
- 심각도: 낮음 / 담당: `g-system`
- 재현: 판매대를 엶
- 기대: "등급 3 · 초당 10회 · 한 번에 5덩어리"가 한 줄이거나 의미 단위로 끊김
- 실제: "… · 한" / "번에 5덩어리"로 단어 중간에서 끊김
- 증거: `docs/qa/results/build/smoke/shots/04-shop.png`
- 원인 추정: 설명 열 폭이 좁음. 열 폭을 넓히거나 `·` 단위로 줄을 나누면 됨
- 수정 확인(88836b5): 상점 변화 항목이 한 줄씩 끊김 없이 나옴(`m1smoke1/shots/06-shop.png`) → **확인됨**

### BUG-003 고프레임에서 점프 불가
- 심각도: 낮음(수직동기 60fps에서는 재현 안 됨) / 담당: `g-gameplay`
- 재현: PlayMode 테스트에서 `vSyncCount=0`, 프레임 제한 없이 실행(약 9000fps) → Space
- 기대: 점프
- 실제: `IsGrounded`가 120프레임 중 0번 true라 점프 입력이 무시됨
- 증거: `InputPathTests` 디버깅 중 측정한 값(grounded 0/120, avgDt 0.00011s)
- 원인 추정: 접지 중 하강 이동량 `-2 × dt`가 `CharacterController.minMoveDistance`(기본 0.001)보다 작아져 이동이 생략되고 `isGrounded`가 false가 됨. 사용자가 수직동기를 끄거나 고주사율에서 프레임 제한이 없을 때 나타날 수 있음. `minMoveDistance = 0` 또는 접지 판정을 별도 레이캐스트로 하면 해결됨
- 테스트는 `Application.targetFrameRate = 120`으로 우회함
- 수정 확인(2026-12-16, 824a7ea): `InputPathTests.UncappedFrameRate_JumpWorks`에서 프레임 제한 없이(2000fps 이상 확인) 접지 유지·Space 점프 통과 → **확인됨**

### BUG-004 사라진 광산에서 저장 복원 시 세계 밖으로 떨어짐
- 심각도: 보통(데이터에서 광산 id를 바꾸거나 지울 때만 발생. 발생하면 진행 불가이고 "처음부터 다시"밖에 없음) / 담당: `g-gameplay` / 커밋 824a7ea
- 재현: 광산 안에서 `ExportState()` → `location`을 데이터에 없는 id로 바꿈(광산 id 변경·삭제와 같음) → `StartGame(save)`
- 기대: 마을이나 바깥의 안전한 곳에서 시작
- 실제: 위치는 바깥으로 처리되지만 좌표는 광산 공간 좌표 그대로임 → (2000, 51, 2)에 놓임. 세계 경계는 ±300. 지형 높이 55 아래로 떨어지고, y < -10이면 같은 x·z의 y=1로 순간 이동해 다시 떨어지기를 반복함(2초 뒤 y=2.94, 접지 안 됨)
- 증거: `game/Assets/Tests/PlayMode/M1SaveRobustnessTests.cs` `UnknownLocation_SavedInsideMine_PlayerLandsInWorld`
- 원인 추정: `M1Game.Restore`의 `target == null` 분기가 높이만 보정하고 x·z가 `WorldBounds` 안인지 보지 않음. 경계 밖이면 마을 시작 위치로 보내면 됨. 데이터 버전이 다를 때(`sameData == false`)도 바깥 좌표가 지형과 맞는지 같은 검사가 필요함
- 수정 확인(472931c, 에디터 PlayMode): `UnknownLocation_SavedInsideMine_PlayerLandsInWorld` 통과 → **확인됨**. 88836b5 빌드에는 아직 들어가 있지 않음. 다음 빌드에서 사용자 사본에 반영됨


### BUG-005 나침반 가장자리 표식 겹침
- 심각도: 낮음 / 담당: `g-system` / 빌드 88836b5
- 재현: 발견한 광산이 둘 이상 시야 밖 같은 쪽(예: 오른쪽)에 있을 때 바깥에서 나침반을 봄. 봇 실행 중 막힌 굴 남쪽에서 북쪽을 볼 때 나옴
- 기대: 가장자리 표식이 겹치지 않게 세로로 쌓거나 가까운 하나만 보임
- 실제: "벌집 광산"과 다른 광산 이름, "156m"·"186m"가 같은 자리에 겹쳐 읽을 수 없음
- 증거: `docs/qa/results/build/m1auto4x/shots/06-plug.png` 나침반 오른쪽 끝
- 원인 추정: 시야 밖 표식을 가장자리 한 x 좌표로 고정함. 같은 쪽 표식끼리 겹침 처리 없음

### BUG-006 가방 무게 표기가 HUD와 판매대에서 다름
- 심각도: 낮음 / 담당: `g-system` / 빌드 84a3c26 + 17d1f95
- 재현: 돌조각 하나(0.05kg)를 주운 뒤 HUD를 보고 판매대를 엶. 공동에서 석탄 등을 주워 무게가 소수 둘째 자리가 되면 더 잘 보임
- 기대: 같은 값이 같은 자릿수·같은 단위 표기로 보임
- 실제: HUD는 "0.05 / 40kg", "174.55 / 320kg", 판매대는 "가방 0.1 / 40 kg"
- 증거: `docs/qa/results/build/ugsmoke4/shots/10-shop.png`(판매대·HUD 동시), `docs/qa/results/build/ugbot-s1/shots/08-cavern-entrance.png`
- 원인 추정: `HudView.cs:187` 형식 `{weight:0.##}...kg`, `ShopView.cs:150` 형식 `{BagWeight:0.#} ... kg`. 한쪽으로 맞추면 됨
- 재확인(빌드 5e13e12): HUD "0.05 / 40kg", 판매대 "가방 0.05 / 40kg"으로 같음(`build/captures/p1/smoke/10-shop.png`). 확인됨

### BUG-007 시작 방에서 HUD 깊이가 "지하 29m"
- 심각도: 낮음 / 담당: `g-system`(표시) / 빌드 5e13e12
- 재현: 새 게임 시작 직후 시작 방에 서서 오른쪽 깊이 게이지를 봄
- 기대: 첫 굴은 지하 30~50m이고 시작 방 바닥이 지하 30m이므로 "지하 30m"
- 실제: "지하 29m"(`build/captures/p1/smoke/10-shop.png`). 공동 입구도 바닥보다 1m 얕게 보일 수 있음
- 원인 추정: `PlayerDepth`가 발 위치(바닥 + 약 0.08~0.1m) 기준이라 29.9 안팎이고, `DepthGaugeView.SetDepth`가 `Mathf.Floor`로 내림. `Mathf.Round` 또는 `Floor(depth + 0.2)`로 바꾸면 됨. 깊이 기록(10m 단위)은 `MaxDepth` 기준이라 영향 없음
- 재확인(빌드 58a03fe, smoke): 시작 방 "지하 30m". 확인됨

### BUG-008 (봇) 벽을 찾지 않고, 공동 거점 전용 장비를 사러 가지 않음
- 심각도: 높음(QA 측정 도구. 게임 자체 결함은 아님) / 담당: `g-gameplay`(`UgAutoPlayer`) / 빌드 5e13e12
- 재현: `-ugAutoplay -ugSpeed 8 -ugLimit 3600 -ugSeed <1·4·6·7·8·10> -noSave`(창 없이)
- 기대: 틈새 빛을 보면 벽 쪽으로 파 들어감(1차 2D 봇은 빛을 본 뒤 1~4분 안에 벽 발견). 공동에 들어가면 공동 거점에서 곡괭이 5단계·드릴을 삼
- 실제
  - 빛은 0:43~4:24에 봄, 벽 발견은 20:42·24:42·52:21·53:51·58:39, 시드 8은 60분 안에 못 찾음. 6시드 모두 `exploreSteps=0`
  - 곡괭이 4단계(21~35분) 뒤 첫 굴에 살 것이 없는데도 계속 첫 굴 한계 깊이(50m)를 팜. 돈 4만~6만이 쌓인 채 25~36분 구매 없음
  - 시드 6: 25:43에 공동에 들어간 뒤 첫 굴로 돌아가 시작 거점에서만 3번 더 팜. 곡괭이 5단계·드릴은 31분 뒤(56:59)에 삼
- 증거: `docs/qa/results/build/p1bot-s<시드>/Player.log`, 요약 `docs/qa/balance.md` P1
- 원인 추정: 3차원 봇의 목표 선택이 "가까운 광맥·아래로 파기"를 벽 찾기보다 앞에 둠. 빛을 본 뒤 벽 쪽 탐색으로 넘어가는 조건이 안 걸림(`exploreSteps++` 경로를 안 탐). 살 것이 남은 거점(공동)을 판매 거점으로 고르는 조건 없음
- 영향: 벽 발견 5분·드릴 시간·성장 간격을 봇으로 잴 수 없음. EditMode 정적 경로 검사로는 시작 방에서 벽까지 무른 길 최단 43.9초(20시드 최악)라 길 자체는 있음

### BUG-009 (봇) 엔딩 뒤 봇이 끝나지 않음
- 심각도: 보통(QA 측정 도구) / 담당: `g-gameplay`(봇)·`g-system`(엔딩 화면) / 빌드 58a03fe
- 재현: `-batchmode -ugAutoplay -ugSpeed 8 -ugLimit 14400 -ugSeed 6 -noSave`
- 기대: 심장석을 캐면 `[UgAuto] heartstone mined`, `summary`, `timeline`, `end seed=… reason=심장석` 뒤 종료(g-gameplay 시드 11은 이렇게 끝났다고 보고됨)
- 실제: 시드 1·6·8 모두 `[UgApp] ending …`과 `[PlayClock] 심장석`까지만 찍히고 `[UgAuto]` 줄이 멈춤. 주기 저장만 계속되고 프로세스가 남아 실제 시간 제한까지 기다림(내가 PID로 종료)
- 증거: `docs/qa/results/build/p2bot-s6/Player.log` 끝부분
- 원인 추정: 빌드에서는 `UgApp`이 엔딩 장면을 열면서 시간·입력을 멈추거나 게임을 바꿔, 봇이 `HeartstoneMined`를 받아 요약을 쓰는 흐름이 돌지 않음. 봇이 `HeartstoneMined`에서 바로 요약·종료하거나, 자동 실행일 때 엔딩 장면이 봇 종료를 막지 않게 하면 됨
- 재확인(빌드 89350b2 부근, 03:26 빌드): 시드 1·4가 `heartstone mined=True`, `end seed=… reason=심장석` 뒤 스스로 종료, `ending closed for autoplay`. 확인됨
- 남은 차이(낮음, g-system 참고): 엔딩 "플레이 시간"이 게임 시간보다 12~13% 김. 시드 1 게임 3:06:41 / 엔딩 3:30:48, 시드 4 게임 2:43:32 / 엔딩 3:03:29. 판매대·메뉴가 열린 동안(게임 시간 멈춤)도 세는 것으로 보임. → g-system 답: 의도(엔딩·제목은 사람이 쓴 시간, 일시정지만 제외). 버그 아님. QA 시간표는 게임 시간 기준이고 사람 체감 시간은 엔딩 값에 가까움(봇 기준 약 1.13배)

