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
| BUG-007 | 시작 방(지하 30m)에서 HUD 깊이가 "지하 29m"로 보임 | 낮음 | g-system | 열림 |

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

