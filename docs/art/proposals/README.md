# 시안 기록

| 번호 | 주제 | 원본 | 아티팩트 | 추천 | 승인 결과 |
|---|---|---|---|---|---|
| 001 | 동굴 광맥 캐기 1인칭 3D 비주얼 3종 (A 등불 갱도 / B 수정 동공 / C 하늘 구멍) | `001-cave-mining.html` | https://claude.ai/artifact/P4QPenK9zvDGAy1YS3CamF | C 기본, 깊이에 따라 A → B | A·B·C 모두 승인 (2026-12-16). 광맥 종류에 따라 동굴 컨셉을 나눠 씀(배치는 `docs/design/01-gdd.md` '동굴 비주얼'). 본 제작은 M0 회색 박스 통과 뒤 지시 예정 |

## 재생성
- 001: `node art-src/cave-concept/build.mjs` (`page.html` + `cave.js` → `docs/art/proposals/001-cave-mining.html`)
- 수정 시 새 아티팩트를 만들지 않고 같은 아티팩트(slug `b2a2b25f-1087-4872-8437-96e9f7ffa1e2`)에 새 버전을 올림
