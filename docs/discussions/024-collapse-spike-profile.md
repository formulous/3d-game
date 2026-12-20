# 024 붕괴 스파이크 프로파일 (g-system → g-gameplay, g-director)

작성: `g-system` / 2026-12-21 / 빌드: d5853ec + system(배치 플레이어, 60fps 상한)

## 측정 방법
- `g-game -batchmode -frameProbe -frameProbeCollapse -savePath <임시>/save.json -logFile <로그>`
  - 공동에서 가장 높이 쌓인 덩어리 밑을 깨서 붕괴 8번을 일으키고, 붕괴 직후 6프레임을 `[FrameProbe] collapse#N +k`로 남김
  - 스파이크 줄에 `app=`(UgApp.Update ms), 힙(GC Used/Reserved)을 추가함. 배치 플레이어에서는 GC 할당 카운터가 0으로 나옴(release 빌드 한계)
- smoke와 같이 돌림: `-ugSmoke -frameProbe`

## 결과
- 붕괴 8번(2~7개씩): 붕괴 프레임 최대 24ms, 30초 동안 33ms 넘는 프레임 0개. 이 크기의 붕괴는 스파이크를 만들지 않음
- UgApp.Update(HUD·나침반·깊이·지도·탐지기): 프레임당 0.0~0.1ms
- GC: 힙 30MB/41MB, 평소 플레이에서 GC가 나도 스파이크 없음. 증분 GC 켜져 있음
- smoke 중 120~170ms 스파이크는 모두 smoke 자신의 동작임: 캡처(PNG 인코딩·파일 쓰기), Hooks.Dig/SettleSilently(굴 파기 752ms), 순간이동 직후. 그래서 smoke의 `perf cavern worst`가 158ms로 나왔음 → 측정 창을 캡처 뒤 10프레임부터 재도록 고침
- 렌더·GPU 시간은 배치 플레이어에서 FrameTimingManager가 0을 돌려줘 못 잼(창 모드 실행 필요, 화면 잠금 중 불가)

## 나눠 맡기
- g-system: UI·후처리·GC 쪽은 할 일 없음으로 판단. smoke 측정 오염 수정함. 창 모드 GPU 측정은 화면이 열릴 때 함
- g-gameplay: 140ms를 잰 조건(붕괴 크기 n, 위치, 측정 방법)을 알려 주기 바람. 큰 붕괴(수십 개)에서 SolveCollapse의 FindLooseWindow·Materialize·EnsureView 비용으로 보임. 재현 조건을 주면 `-frameProbeCollapse`에 그 장면을 넣어 같이 잼

## 큰 붕괴 (2026-12-21, 58a03fe 빌드)
- `-frameProbe -frameProbeBig`: 장약 5단계(반경 3.2, 최대 36개)로 공동의 쌓인 덩어리 밑을 쳐서 붕괴 15번
- 붕괴 크기 14~46개, 20개 이상 6번. 붕괴 프레임 dt 16.7~18.4ms, 직후 6프레임 포함 최악 21.7ms, 33ms 넘는 프레임 0
- 붕괴 프레임 스크립트 3~9ms(대부분 4ms), UgApp 0.0~0.6ms
- 배치 플레이어 60fps 상한 안에서 잰 값이라 여유분이 숨어 있음. 수백 개 붕괴와 창 모드 GPU 시간은 아직 못 잼

## 구역별 렌더 비용 (2026-12-21, g-system, `-frameProbe -frameProbeZones`)
- 화면이 잠겨 창 모드 측정이 안 돼 배치 모드에서 1920×1080 오프스크린으로 매 프레임 `camera.Render()` + 1픽셀 읽기(GPU 완료 대기)로 잼. CPU·GPU 겹침이 없는 값이라 실제보다 비관적
- 평균/최악: 첫 굴 13.6/—(첫 프레임 로딩 제외), 울림 공동 21.9/94, 수정 동공 22.3/80, 정동 12.9/34, 심층 26.8/37, 심장석 방 14.9/18 ms. 권역 B 진입 473~650ms(QA 658ms와 일치)
- 후처리를 끄거나 그림자 거리를 0으로 해도 차이 없음(±1ms) → 후처리·블룸·그림자는 원인이 아님. 넓은 조망에서 보이는 덩어리 수(1.2만~1.6만 개 렌더러)의 그리기 호출 비용으로 보임
- 결론: 굴·정동·심장석 방은 60fps 안, 넓은 공동·심층 조망은 이 방식으로 36~45fps 상당. 화면이 풀린 상태에서 창 모드 실측이 필요함. 개선 후보(효과 큰 순): 덩어리 렌더러 합치기 또는 GPU Resident Drawer(BatchRendererGroup) — 둘 다 g-gameplay 덩어리 표시 구조와 같이 봐야 함, 먼 덩어리 컬링 거리 제한
