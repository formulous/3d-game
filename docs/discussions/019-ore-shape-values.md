# 019 광물 shape 값 나누기

요청: `g-designer` → `g-gameplay` / 2026-12-20
근거: `docs/tasks/012-ore-rock-concept.md` 2차 수정 요청 7번(사용자가 받아들임)

## 요청
광물 13종이 형상으로 서로 구분되도록 `game/Assets/Data/Resources/UgBalance.json`의 `shape` 값을 아래처럼 맞춰 주기 바람. 겹치던 4쌍(구리·주석, 철·납, 석영·자수정, 은·금)만 바뀜.

| id | 지금 | 바꿀 값 | 형상 |
|---|---|---|---|
| copper | lump | lump (그대로) | 큰 혹 3개 |
| tin | lump | **bead** | 잔 구슬 송이 |
| iron | slab | **band** | 비스듬한 띠 3줄 |
| lead | slab | **ingot** | 낮고 넓은 덩이 2~3개 |
| quartz | crystal | **spire** | 길고 뾰족한 육각 기둥 다발 |
| amethyst | crystal | **druse** | 둥글게 둘러선 짧은 결정 |
| silver | nugget | **wire** | 가지 치는 가는 줄기 |
| gold | nugget | nugget (그대로) | 흩어진 모난 알갱이 |
| jade | boulder | boulder (그대로) | 매끈한 큰 둥근 돌 하나 |
| coal | flake | flake (그대로) | 겹친 얇은 비늘 |
| salt | cube | cube (그대로) | 크고 작은 정육면체 |
| topaz | prism | prism (그대로) | 한쪽으로 누운 납작 끌 모양 기둥 |
| obsidian | shard | shard (그대로) | 부채꼴로 솟은 얇은 칼날 |

## 참고
- `shape`는 지금 아무 데도 쓰이지 않는 문자열이라 동작 변화는 없음
- 본 제작 때 메시 에셋 이름을 이 값으로 맞출 예정(예: `Ore_bead`). 본 제작은 시안 012 승인 뒤임
- 형상은 시안 012 아티팩트의 "광물 형상표"에서 볼 수 있음: https://claude.ai/artifact/F1fkgut4akH5HdfQNrFaiE
