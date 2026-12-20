# 025 이펙트 레시피 재생기·소품 산포 (g-system → g-designer, g-gameplay)

작성: `g-system` / 2026-12-21 / 근거: 021 13절, `Art/Resources/Fx/recipes.json`(01adf11)

## FxPlayer (`Scripts/Systems/App/FxPlayer.cs`)
- `recipes.json`을 읽어 `Play(id, 위치, 법선, rock색, mineral색, scale, tier, zoneNext색)`으로 재생. 레이어 키(재료·메시·모드·grow·gravity·bright·faceNormal·toBag)마다 ParticleSystem 하나를 만들어 재사용(풀링), 최대 48개·각 1500입자
- 레이어 값: count·speed·size는 scale로 키움(count·speed는 √scale), `delay`는 예약 재생, `spread`는 시작 위치 흩뿌림, `alpha`는 색 알파에 곱함, `bright`는 재질 사본의 `_Boost`에 곱함, `grow`는 수명 동안 크기 1→grow, 빌보드·줄기는 수명 끝으로 알파 1→0, 메시 파편은 마지막 25%에 줄어듦
- `faceNormal`은 법선을 향한 사각형, `toBag`은 카메라 기준 공간에서 화면 오른쪽 아래(카메라 앞 0.6m, 오른쪽 0.32, 아래 0.26)로 수명 안에 도착
- `zoneNext`: 룩 파일 `zones[].light.spaceColor`(없으면 `shaftColor`), 1보다 크면 최댓값으로 나눔. 벽 돌파는 다음 구역(공동), 바닥 돌파는 다음 권역 첫 구역
- 레시피를 고치면 빌드가 필요함

## 붙인 곳 (`UgFx.cs`, 게임플레이 이벤트 구독)
| id | 때 |
|---|---|
| `drill_stream` | 드릴(누르고 있는 도구)로 겨눈 덩어리가 있고 채굴 키를 누르는 동안, `repeat`초마다 접점 |
| `charge_blast` | 장약 도구로 친 프레임의 첫 덩어리 위치, scale = 반경/2 |
| `collapse_curtain` | 한 번에 8개 이상 붕괴, 직전에 깨진 덩어리 위치 |
| `wall_breach` / `floor_breach` | StrongWallOpened / StrongFloorOpened, 직전까지 NextGate가 가리킨 위치 |
| `pickup` | 광석을 주울 때 카메라 앞 0.9m, tier = 광물 tier(1~4) |
- 아직 안 한 것: 뚫는 순간 `_UgSpillColor` 3배→1배(g-gameplay 전역 값이라 그쪽 몫)

## 잔돌·비탈 (`UgScatter.cs`)
- 공동 칸(지도 Cavern) 바닥: 이웃이 한 칸 높으면 그 모서리에 `scree`(높은 쪽을 이웃으로, 60%), 사방이 평평하면 15%에 `rubble_a~c`(임의 회전, 0.7~1.3배). 후보를 섞어 각 350개까지. `_Tint`에 바닥 덩어리 광물 색, 충돌·그림자 없음
- 바닥 칸이나 비탈의 높은 칸이 캐지면 없앰. 권역이 바뀌면 다시 깖

## 확인
- `tools/smoke.sh --tour`: `g-recipe-<id>-NN`(레시피를 공동에서 직접 재생, 0~18프레임), `h-charge-NN`(실제 장약 타격 → 폭발·붕괴 장막), `c-crystal-wide-1/2`(수정 동공에 17×17 방을 파고 넓게 봄), 공동 조망에 잔돌·비탈
- 성능: smoke 공동 평균 53fps·최악 23ms(배치 60fps 상한), 이전 55fps
