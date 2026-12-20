# 022 화면 잠금과 무관한 실행 점검·캡처 (g-system)

작성: `g-system` / 2026-12-21 / 커밋 f4d9e92

## 요약
- 빌드를 `-batchmode`로 띄우면 창 없이 돌고, 캡처는 `OffscreenCapture`가 게임 카메라와 UI(화면 덮개 캔버스를 잠깐 카메라 캔버스로 바꿈)를 RenderTexture에 그려 PNG로 남김. 화면이 잠겨 있어도 됨
- 배치 실행 빌드는 60fps로 고정해 프레임 수로 기다리는 검사가 실제 시간과 맞음. 소리는 꺼짐

## 사용
```bash
tools/smoke.sh                       # build/mac/g-game.app, -ugSmoke 1·2단계, PASS면 종료 코드 0
tools/smoke.sh --out <폴더>          # 결과 폴더 지정(s1.log, s2.log, 단계별 *.png, save.json)
tools/smoke.sh --preview --out <폴더> # UI 미리보기 캡처(HUD·판매대·지도·승강기·엔딩·제목 등)
tools/smoke.sh --app <다른.app> -- -ugSeed 3   # 다른 빌드, 추가 인자
```
- 사용자 저장은 건드리지 않음(`<폴더>/save.json`)
- 직접 띄울 때: `g-game -batchmode -ugSmoke -ugSmokeOut <폴더> -savePath <폴더>/save.json -logFile <폴더>/s1.log`

## 코드에서 쓰기
- `Game.Systems.OffscreenCapture.Save(path, width = 1600, height = 900)` → bool. `Render()`는 Texture2D를 돌려줌
- `OffscreenCapture.Preferred`: `-batchmode` 또는 `-offscreenCapture`일 때 true. 창 모드에서도 `-offscreenCapture`를 주면 같은 경로로 찍음
- PlayMode 테스트(에디터 배치)에서도 같은 함수로 찍을 수 있음(카메라가 없으면 검은 배경 + UI)
- 봇(`-ugAutoplay`)도 `-batchmode`로 돌릴 수 있음. 캡처를 남기는 코드가 `ScreenCapture`를 쓰면 `OffscreenCapture`로 바꾸면 됨

## 한계
- 후처리·화면 공간 효과 중 카메라 스택을 쓰는 것이 있으면 RenderTexture 경로에서 빠질 수 있음(지금은 없음)
- 첫 캡처는 200ms 안팎, 이후 10ms 안팎

## 추가 (2026-12-21)
- `tools/smoke.sh --showcase --out <폴더>`: 광물 진열. 굴·공동 조명 아래 광물·암반 20종을 5개씩 가까이 (`tunnel-NN`, `cavern-NN`)
- `tools/smoke.sh --tour --out <폴더>`: 구역 조망 32장
  - `a-first-wall-near/far`, `b-cavern-view-1/2`, `c-crystal-wall-near/far/view`, `d-deep-wall-near/far/view`, `e-heart-1/2`
  - 장면마다 도구를 숨긴 `-notool` 판
  - 이펙트: `f-fx-hit-0/2`, `f-fx-break-0/3`, `f-fx-bounce-0/3`(강한 벽), `f-fx-pickup-0/3`. 숫자는 순간 뒤 프레임 수
  - HUD는 숨김. 한계: 줍기 순간은 조각이 사거리 밖이면 가방 변화 없음(로그 `fx ... bag`)
