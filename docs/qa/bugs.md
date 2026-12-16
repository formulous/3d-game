# 버그 목록

심각도: 치명 / 높음 / 보통 / 낮음. 상태: 열림 / 수정됨 / 확인됨

| ID | 제목 | 심각도 | 담당 | 상태 |
|---|---|---|---|---|
| BUG-001 | 판매대·일시정지 화면 위에 조준점이 그대로 보임 | 낮음 | g-system | 열림 |
| BUG-002 | 판매대 드릴 설명이 "한 / 번에 5덩어리"로 끊겨 두 줄이 됨 | 낮음 | g-system | 열림 |
| BUG-003 | 프레임이 아주 높으면(수직동기 꺼짐, 약 2000fps 이상) 점프가 안 됨 | 낮음 | g-gameplay | 확인됨 |
| BUG-004 | 광산 안에서 저장한 뒤 그 광산 id가 데이터에서 사라지면 세계 밖 허공에서 끝없이 떨어짐 | 보통 | g-gameplay | 열림 |

## 상세

### BUG-001 판매대·일시정지 화면 위에 조준점이 그대로 보임
- 심각도: 낮음 / 담당: `g-system` / 빌드: 191084b(코드 = 5da6468)
- 재현: 등급이 부족한 덩어리를 조준한 채 판매대를 엶(또는 ESC 일시정지)
- 기대: 메뉴가 열려 있는 동안 조준점 숨김
- 실제: 판매대 패널 한가운데 "×"가, 일시정지 화면 감도 슬라이더 밑에 링이 겹쳐 보임
- 증거: `docs/qa/results/build/smoke/shots/04-shop.png`, `09-pause.png`
- 원인 추정: `M0App.Update`가 메뉴 열림과 관계없이 `Hud.SetAim`을 호출함. HUD 캔버스가 메뉴 아래 순서지만 메뉴 배경이 반투명이라 비침

### BUG-002 판매대 드릴 설명 줄바꿈
- 심각도: 낮음 / 담당: `g-system`
- 재현: 판매대를 엶
- 기대: "등급 3 · 초당 10회 · 한 번에 5덩어리"가 한 줄이거나 의미 단위로 끊김
- 실제: "… · 한" / "번에 5덩어리"로 단어 중간에서 끊김
- 증거: `docs/qa/results/build/smoke/shots/04-shop.png`
- 원인 추정: 설명 열 폭이 좁음. 열 폭을 넓히거나 `·` 단위로 줄을 나누면 됨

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
