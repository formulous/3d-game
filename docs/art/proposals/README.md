# 시안 기록

| 번호 | 주제 | 원본 | 아티팩트 | 추천 | 승인 결과 |
|---|---|---|---|---|---|
| 001 | 동굴 광맥 캐기 1인칭 3D 비주얼 3종 (A 등불 갱도 / B 수정 동공 / C 하늘 구멍) | `001-cave-mining.html` | https://claude.ai/artifact/P4QPenK9zvDGAy1YS3CamF | C 기본, 깊이에 따라 A → B | A·B·C 모두 승인 (2026-12-16). 광맥 종류에 따라 동굴 컨셉을 나눠 씀(배치는 `docs/design/01-gdd.md` '동굴 비주얼'). 본 제작은 M0 회색 박스 통과 뒤 지시 예정 |
| 011 | HUD 가방 실루엣 4종, 3/4 각도 (A 가죽 트렁크 / B 등산 배낭 / C 더플백 / D 바퀴 캐리어) | `011-bag-silhouette.html` | https://claude.ai/artifact/28VGvE5LsGUcZBbcEaRZW4 | A, 빈 부분은 흐린 흰색, 숫자는 가방 왼쪽 | **사용자 확정 (2026-12-20, 커밋 `b13e12c` 그대로).** 4종 대신 사용자가 참고 그림 제시(2026-12-20). 같은 유형의 캔버스 배낭(덮개·버클 끈 두 줄·앞/옆주머니·어깨끈)으로 최종안 제작, 회색 실루엣에 흰색 차오름. 이후 사용자 수정 요청으로 안쪽 선을 없앤 속이 찬 단색 실루엣(참고 그림과 같은 방향·각도)으로 교체. 최종: 안쪽 선도 명암도 없는 평평한 단색(빈 부분 회색, 찬 부분 순수한 흰색), 가득 참은 가방 색 대신 숫자만 검붉은 색 `#C62D26`(명암 넣은 안은 사용자가 반려). 같은 아티팩트 새 버전으로 올림. 마스크는 `game/Assets/Art/UI/Resources/UI/BagSilhouette.png` |
| 012 | 광물 13종·암반 7등급. 1차: 은근히 보이는 격자 3종(각진 원석 / 붓질 바위 / 맞물린 석축). 2차: 틈 없는 암벽 + 희미한 경계선 3종 (A 깎인 암벽 / B 둥근 바위벽 / C 층진 암벽) | `012-ore-rock.html` | https://claude.ai/artifact/F1fkgut4akH5HdfQNrFaiE | 2차: C + 경계선 "옅음" + 조준 강조, 차선 A | 1차는 사용자 반려(2026-12-20, 격자가 너무 선명함. 1차 원본은 커밋 `fcdb89d`). 2차 요청 반영: 틈 제거, 칸 경계는 선 표기(4단계 + 조준 강조), 광물 칸은 광물 덩어리 자체, 틈새 빛은 경계선·실금이 빛나는 표현. shape 값 나누기는 승인(`docs/discussions/019-ore-shape-values.md`). **2차 C안 확정(2026-12-20, 결정 D1: C 층진 암벽 + 옅은 경계선 + 조준 강조, 판정 어긋남 10cm 이하)**. 본 제작 완료: `game/Assets/Art/Resources/Chunks/`(커밋 `c8f513d`, `ae913e8`) |

## 재생성
- 001: `node art-src/cave-concept/build.mjs` (`page.html` + `cave.js` → `docs/art/proposals/001-cave-mining.html`)
- 수정 시 새 아티팩트를 만들지 않고 같은 아티팩트(slug `b2a2b25f-1087-4872-8437-96e9f7ffa1e2`)에 새 버전을 올림
- 011: `node art-src/bag-silhouette/build.mjs <임시 폴더>` (`shape.mjs` + `page.html` → 시안 HTML과 PNG 마스크). 아티팩트 slug `0924c511-3fbd-4406-a90f-0935097824c5`
- 012: `node art-src/ore-rock/build.mjs` (`page.html` + `ore.js` → `docs/art/proposals/012-ore-rock.html`). 아티팩트 slug `7177d2e2-e837-4b2a-a628-87b626a7921b`. 정지 캡처용 해시 `#shot-<wall|compare|spec|grades|cracks|traces|pieces|issues|leak>-<A|B|C>[-g0~g3|-aim|-cavern|-gray|-shape|-top|-bottom|-left|-right|-back|-up|-down|-hit]`, 전체 강제 렌더 `#all`
