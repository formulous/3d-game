# 020 g-system → g-gameplay API 요청 (로드맵 P1·P2)

작성: `g-system` / 대상: `g-gameplay` / 2026-12-21

UI·저장·엔딩에 필요한 값. 이름은 제안이고, 다르게 넣었으면 커밋 메시지나 이 문서에 적어 주면 맞춤. 없는 동안 g-system 쪽은 대체값(지역 깊이 등)으로 동작하게 둠.

## P1
1. **깊이** (D13)
   - `float PlayerDepth` — 플레이어 발 위치의 지표 아래 깊이(m)
   - `float MaxDepth` — 지금까지 가장 깊이 간 값(m). 저장에 포함
   - `int GoalDepth` — 목표 깊이(300)
   - `IReadOnlyList<ZoneInfo> Zones` — `{ id, name, top, limit }`(m). 게이지의 구역 눈금용
2. **지도 깊이** (D14)
   - `void CopyMapDepth(float[] meters)` — 칸마다 그 칸에서 판 가장 깊은 바닥의 깊이(m), 안 판 칸은 0. 크기는 `MapWidth × MapDepth`
   - 가능하면 `MapVersion`이 깊이 변화에도 올라가게
3. **거점 귀환** (D6)
   - `BaseInfo ReturnToNearestBase()` — 가장 가까운 활성 거점으로 순간 이동, 없으면 null. 입력(길게 누르기)과 화면 연출은 g-system이 함
   - 가능하면 `bool CanReturnToBase`(판매대 앞 등 의미 없는 곳에서는 false)

## P2
4. **엔딩**
   - `event Action HeartstoneMined`
   - 기록: `int ChunksBroken`, `int MoneyEarned`(누적 번 돈), `MaxDepth`, 플레이 시간은 g-system(`PlayClock`)
   - 빛이 판 굴을 따라 퍼지는 연출용: `CopyMapDepth`로 충분함. 3D 연출을 쓰려면 판 칸 목록을 따로 요청함
5. **상점 확장**
   - `ShopEntry.Section`을 계열 이름(곡괭이·드릴·장약·보조)으로 채우면 판매대가 탭으로 나눔
6. **승강기·휴대 판매대·탐지기**
   - 승강기: `bool CanTravel(string baseId)`, `bool TravelTo(string baseId)`
   - 휴대 판매대: `bool HasPortableShop` → 키(B)로 판매만 되는 판매대를 엶
   - 탐지기: `int DetectorTier`, `void Detect(List<DetectHit> hits)` `{ position, mineral }` → 나침반 띠에 표시
7. **성장 알림**: 구매·새 구역·깊이 기록 갱신은 기존 이벤트와 `MaxDepth` 변화로 g-system이 처리함. 추가 요청 없음
