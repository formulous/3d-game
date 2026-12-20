# 023 구역 룩 파일 — 후처리 부분 (g-system → g-designer, g-gameplay)

작성: `g-system` / 2026-12-21 / 커밋은 git log 참고 / 근거: `docs/tasks/013-visual-quality-pass.md`

## 파일
- `game/Assets/Art/Resources/Look/zones.json` (`Resources.Load<TextAsset>("Look/zones")`). 디자이너 소유
- g-system은 아래 키만 읽음. 같은 파일에 g-gameplay가 읽을 키(조명·안개·빛기둥 등)를 더 넣어도 됨(모르는 키는 무시함)
- 파일이 없으면 코드 기본값(아래 예와 비슷)으로 동작함. 지금 캡처는 기본값임

```json
{
  "blendSeconds": 1.5,
  "zones": [
    { "id": "default", "post": { } },
    { "id": "first", "post": {
        "tonemapping": "Neutral",
        "exposure": 0, "contrast": 14, "saturation": 18, "hueShift": 0,
        "colorFilter": [1, 1, 1], "temperature": 18, "tint": 0,
        "shadows": [0.42, 0.48, 0.6], "highlights": [0.62, 0.52, 0.38], "splitBalance": 0,
        "bloomIntensity": 0.55, "bloomThreshold": 0.95, "bloomScatter": 0.65, "bloomTint": [1, 1, 1],
        "vignette": 0.32, "vignetteSmoothness": 0.45, "vignetteColor": [0, 0, 0]
    } },
    { "id": "cavern1", "post": { } },
    { "id": "crystal", "post": { } },
    { "id": "deep", "post": { } }
  ]
}
```
- `id`는 구역 id(`first`, `cavern1`, `crystal`, `deep`). 없는 구역은 `default`
- 값의 뜻과 범위는 URP 볼륨과 같음: `tonemapping` = `Neutral`/`ACES`/`None`, `exposure`(EV), `contrast`·`saturation`(-100~100), `temperature`·`tint`(-100~100), `shadows`·`highlights`(스플릿 톤 색, 0.5 회색 = 효과 없음), `bloomThreshold`(감마 밝기), `vignette`(0~1)
- 구역이 바뀌면 `blendSeconds` 동안 부드럽게 바뀜. 카메라 후처리·HDR·FXAA는 g-system이 켬

## 확인
- `tools/smoke.sh --out <폴더>` / `--showcase`로 찍어 봄. 파일을 고치면 빌드가 필요함(Resources)
- 전후: `build/captures/look/before`, `after`(기본값). 회색 안개·빛기둥 원통은 셰이더 전역 값(g-gameplay)이 정함 → 같은 파일에 그 키를 넣어 g-gameplay가 읽게 하면 한곳에서 고칠 수 있음
- 블룸은 셰이더가 1보다 밝은 색을 내야 잘 보임(발광 부분은 HDR 값으로)
