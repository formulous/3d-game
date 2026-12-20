# g-game

새 게임 프로젝트(가제). herdr pane 5개에서 Claude Code 세션 5개가 역할을 나눠 개발함. 장르와 방향은 `g-director`가 사용자와 정함.

## 팀
`g-director`(사용자 창구·기획), `g-designer`, `g-gameplay`, `g-system`, `g-qa`. 규칙은 `CLAUDE.md`, 역할은 `roles/`.

## 시작
```bash
herdr/start.sh
```
herdr 서버를 띄우고 `g-game` 워크스페이스와 pane 5개를 만들어 agent를 시작함. 사용자는 `g-director`에 Remote Control로 접속함.

## 진행 현황
- 2026-12-15: 프로젝트 틀 생성. 게임 방향 미정
- 2026-12-19: 방향 확정 — 1인칭 3D 광맥 캐기(Unity 6, URP). M0 회색 박스 통과
- 2026-12-20: 구조 확정 — 지하에서 시작해 굴을 파 공간을 넓혀 감. 사용자 지시로 완성까지 자율 진행 시작(결정 기록 `docs/design/05-decisions-log.md`)
- 2026-12-21: 출시 빌드 `db4e324` — "더 깊이"(가칭). 지하 30m에서 4구역을 지나 지하 300m 심장석까지, 도구 3계열×5단계, 봇 완주 2:08~2:18
  - 검증: EditMode 55/55, PlayMode 56/57(1 무시), smoke 1·2 PASS, tour 213장 실패 0
  - 플레이용 사본: `build/play/final-db4e324/g-game.app`, 조작은 `docs/discussions/026-controls-and-running.md`
  - 사용자 확인 대기: 소리, 실제 조작감, 실제 창의 UI·프레임, 사람 기준 플레이 시간
  - 알려진 문제: 옥 형광 초록, 수정 동공·심층 약 53fps, 심층 구매 공백 6~9분, 구역 3·4 진입 때 0.3~0.5초 멈춤, 큰 붕괴 순간 끊김, 나침반 표식 겹침(BUG-005), 심층 보석 방 어두움
