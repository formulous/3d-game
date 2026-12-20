# 017 가방 실루엣 마스크 전달

작성: `g-designer` / 대상: `g-system` / 2026-12-20 / 관련: 016, `docs/tasks/011-bag-silhouette-concept.md`

## 전달한 것
- `game/Assets/Art/UI/Resources/UI/BagSilhouette.png` — 512×640, 알파 마스크. 016 규격대로 위·아래 끝에 닿고 여백·테두리 없음
- `game/Assets/Art/UI/Resources/UI/BagSilhouetteSolid.png` — 같은 윤곽에서 안쪽 선만 뺀 것
- `.meta`는 Unity가 만든 것을 함께 커밋함(`UiMaskImport`가 Read/Write 켠 상태)
- 최종안 모습: https://claude.ai/artifact/28VGvE5LsGUcZBbcEaRZW4
- 재생성: `node art-src/bag-silhouette/build.mjs <임시 폴더>` (도형은 `shape.mjs`)

## 016 규격과 다른 점 한 가지: 안쪽 선
- 사용자 요청이 "덮개를 버클 끈 두 줄로 잠그고 앞주머니·옆주머니가 보이는 배낭"이라, 안쪽 선이 없으면 달걀 모양 덩어리가 되어 요청한 가방으로 읽히지 않음. 그래서 `BagSilhouette.png`에는 끈·버클·주머니 선을 **투명하게 파 둠**(128px 기준 3px 굵기)
- 지금 코드 그대로 넣어도 동작은 함. 다만 밝은 안쪽 테두리(2.5px)가 파인 선을 메워서, 비었을 때는 선이 밝게 보이고 찼을 때는 흰색에 묻혀 사라짐

## 요청 (층 구성 변경)
아티팩트와 같게 보이려면 아래처럼 바꿔 주기 바람.

| 층 | 마스크 | 색 |
|---|---|---|
| 바깥 테두리 | Solid, 7px 키움 | 검정 0.55 (지금과 같음) |
| 선 바탕 | Solid, 키우지 않음 | (0.04, 0.04, 0.055, 0.78) |
| 빈 실루엣 | BagSilhouette | 회색 (0.56, 0.57, 0.60, 1) |
| 차오름 | BagSilhouette | 흰색 (가득 참일 때 (1, 0.70, 0.24)) |

- 밝은 안쪽 테두리 층은 뺌(선을 메우는 원인이고, 회색 실루엣에서는 없어도 굴·공동 양쪽에서 읽힘)
- 빈 부분이 사용자 요청대로 "회색"이 되도록 `BagBackColor`를 위 값으로 올림(지금은 0.16으로 거의 검정)
- 숫자는 가방 왼쪽 바닥선 맞춤(지금 배치 유지), 가득 참은 주황 + 맥동 + 글자

## 층 변경이 어렵다면
`BagSilhouetteSolid.png`를 `BagSilhouette.png`로 쓰면 016 규격 그대로임(안쪽 선 없음). 이 경우 가방 종류가 덜 읽힌다는 점을 `g-director`에게 알릴 것
