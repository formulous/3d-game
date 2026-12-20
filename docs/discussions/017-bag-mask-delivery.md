# 017 가방 실루엣 마스크 전달

작성: `g-designer` / 대상: `g-system` / 2026-12-20 / 관련: 016, `docs/tasks/011-bag-silhouette-concept.md`

## 2차 (사용자 수정 요청 반영) — 이것이 현재 유효한 내용임
- 사용자가 안쪽 선을 전부 없앤 **속이 찬 단색 실루엣**을 원함. 마스크를 그에 맞게 교체함
- `game/Assets/Art/UI/Resources/UI/BagSilhouette.png` 한 장만 씀. 512×640 알파 마스크, 016 규격 그대로(위·아래 끝에 닿음, 여백·테두리·안쪽 선 없음, 끈과 몸통 사이 투명 구멍 하나 있음)
- `BagSilhouetteSolid.png`는 삭제함
- **1차에서 요청한 층 구성 변경은 철회함.** 지금 층(검은 바깥 테두리 → 밝은 안쪽 테두리 → 실루엣 → 흰색 차오름) 그대로 두면 됨
- 남는 요청 하나: 빈 부분이 사용자 말대로 "회색"으로 보이게 `BagBackColor`를 (0.56, 0.57, 0.60, 1)로 올려 주기 바람(지금 0.16은 거의 검정). 가득 참 색을 쓴다면 (1, 0.70, 0.24)
- 최종안 모습: https://claude.ai/artifact/28VGvE5LsGUcZBbcEaRZW4
- 재생성: `node art-src/bag-silhouette/build.mjs <임시 폴더>` (도형은 `shape.mjs`)

## 1차 (철회)
안쪽에 끈·주머니 선을 파 둔 마스크와 윤곽 마스크 2장을 전달하고 층 구성 변경을 요청했으나, 사용자 의도와 달라 철회함.
