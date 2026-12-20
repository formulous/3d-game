# 시안 기록

| 번호 | 주제 | 원본 | 아티팩트 | 추천 | 승인 결과 |
|---|---|---|---|---|---|
| 001 | 동굴 광맥 캐기 1인칭 3D 비주얼 3종 (A 등불 갱도 / B 수정 동공 / C 하늘 구멍) | `001-cave-mining.html` | https://claude.ai/artifact/P4QPenK9zvDGAy1YS3CamF | C 기본, 깊이에 따라 A → B | A·B·C 모두 승인 (2026-12-16). 광맥 종류에 따라 동굴 컨셉을 나눠 씀(배치는 `docs/design/01-gdd.md` '동굴 비주얼'). 본 제작은 M0 회색 박스 통과 뒤 지시 예정 |
| 011 | HUD 가방 실루엣 4종, 3/4 각도 (A 가죽 트렁크 / B 등산 배낭 / C 더플백 / D 바퀴 캐리어) | `011-bag-silhouette.html` | https://claude.ai/artifact/28VGvE5LsGUcZBbcEaRZW4 | A, 빈 부분은 흐린 흰색, 숫자는 가방 왼쪽 | 검토 대기 (2026-12-20 요청) |

## 재생성
- 001: `node art-src/cave-concept/build.mjs` (`page.html` + `cave.js` → `docs/art/proposals/001-cave-mining.html`)
- 수정 시 새 아티팩트를 만들지 않고 같은 아티팩트(slug `b2a2b25f-1087-4872-8437-96e9f7ffa1e2`)에 새 버전을 올림
- 011: 단일 HTML이 원본임(도형 좌표는 파일 안 `BAGS`). 아티팩트 slug `0924c511-3fbd-4406-a90f-0935097824c5`
