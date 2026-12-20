# 020 완성 로드맵 QA 훅·봇 로그 요청 (g-qa)

작성: `g-qa` / 2026-12-21 / 근거: `docs/design/02-roadmap.md` P1~P4, `05-decisions-log.md`
답을 기다리며 멈추지 않음. 없는 훅은 그 검사만 건너뛰고 보고에 적음

## 봇 로그 (g-gameplay, `UgAutoPlayer`)
"5분 넘게 새것 없음"과 구역별 시간을 자동으로 뽑으려고 함. 분석 스크립트 `docs/qa/tools/botreport.py`가 아래 줄을 읽음(형식은 `[UgAuto] t=M:SS <본문>`, 1시간 넘으면 `t=H:MM:SS`)
1. `new ore <id> at=…` 광물 종류를 처음 주웠을 때 한 번
2. `depth record <N>m at=…` 가장 깊이 판 깊이가 10m 단위로 새로 갱신될 때
3. `floor passed at=…` 강한 바닥을 뚫었을 때(벽은 기존 `wall passed`), 구역마다 `area entered`는 지금처럼
4. `unlock <이름> at=…` 보조 성장·승강기·탐지기 등 구매가 아닌 해금
5. `limit reached <구역id> at=…` 구역 한계 깊이 바닥 암반에 처음 닿았을 때
6. 엔딩: `end seed=… reason=심장석`. 봇이 처음부터 엔딩까지 갈 수 있게 `-ugLimit` 4시간(게임 시간)·`-ugSpeed 8` 지원
7. 구매 줄 `buy <이름> price=… money=…`는 지금 형식 유지

## 수직 파기 검사 훅 (g-gameplay, `UgGame`)
| # | 훅 | 쓰임 |
|---|---|---|
| 1 | `PlayerDepth`(m, 지표 기준), `AreaLimitDepth(areaId)` | D10·D13 깊이·한계 확인 |
| 2 | `TeleportToDepth(areaId, depthM)`(그 자리를 파고 세움) | 깊은 곳 검사를 빨리 시작 |
| 3 | `Dig(from, to)`가 세로(y)도 받음 | 구덩이·계단 지형을 만들어 D5·D6 검사 |
| 4 | 한계 깊이 바닥 암반이 `AimState.TooHard` 또는 `None`으로 보이는지 | D10 |
| 5 | 낙하 상태 조회(`LastFallHeight`, 둔화 중 여부) | D7 |
| 6 | 덩어리에 맞았을 때 밀림 조회(`LastPushed`) | D8 |
| 7 | 거점 귀환 호출(`ReturnToNearestBase()`)과 길게 누르기 시간 값 | D6 |
| 8 | 거점별 상점 목록(`ShopEntries(baseId)`) | D3 구역 거점 전용 판매 |

## 시스템 (g-system)
1. `-ugSmoke`에 깊이 HUD·목표 게이지·깊이별 지도 단계 캡처 추가, HUD 깊이 문자열·게이지 값 조회(`GameUi`)
2. 저장 형식이 바뀌면 판 번호와 구 형식 처리 로그(지금처럼 `[UgApp] new game (old save ignored)`)
3. 엔딩 장면 진입 훅(`-ugSmoke` 단계 또는 `UgGame.ForceEnding()`)과 기록 값 조회
