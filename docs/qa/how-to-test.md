# 테스트 실행 방법

모든 Unity 실행은 `tools/unity.sh`를 거침(잠금으로 직렬화, 소리 끔). 저장소 루트에서 실행함.

## EditMode
```bash
tools/unity.sh -runTests -testPlatform EditMode -testResults "$PWD/docs/qa/results/editmode.xml" -logFile -
```

## PlayMode
화면 캡처가 필요하므로 `-nographics`를 붙이지 않음.
```bash
tools/unity.sh -runTests -testPlatform PlayMode -testResults "$PWD/docs/qa/results/playmode.xml" -logFile -
```
- 스크린샷: `docs/qa/results/shots/`
- 일부만 실행: `-testFilter <이름 또는 정규식>`, 카테고리: `-testCategory <이름>`

- PlayMode 입력 테스트는 `InputTestFixture`(가상 키보드·마우스)를 씀. 배치모드는 프레임 제한이 없어 `targetFrameRate = 120`으로 고정함
- 배치모드에서는 `Cursor.lockState`가 바뀌지 않음 → `Cursor.visible`만 검사하고, 실제 잠금은 빌드에서 확인

## 결과 확인
```bash
grep -o 'result="[A-Za-z]*" total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' docs/qa/results/*.xml
```
`docs/qa/results/`는 커밋하지 않음(.gitignore).

## 빌드 플레이
- 빌드는 `g-system`이 냄: `build/mac/g-game.app`
- 로그: `~/Library/Logs/g-game/g-game/Player.log` 또는 `-logFile <경로>`
- 사용자가 `build/play/` 사본으로 플레이 중일 수 있으므로 앞으로 띄우지 않음. `open -g -n -a build/mac/g-game.app --args -logFile <고유경로> ...`로 띄우고, `pgrep -f -- "-logFile <고유경로>"`로 내 PID를 찾아 그 PID만 종료함
- 빌드는 스크래치 폴더로 복사한 사본을 띄움(`QA_APP=<사본> runbuild.sh <라벨> <제한초> <인자...>`). 실행 중에 g-system이 빌드를 다시 내도 영향 없음
- 기본은 창 없이 `-batchmode`로 띄우고 PID를 직접 잡음(화면 잠금과 무관, 포커스를 뺏지 않음, 60fps 고정이라 프레임 수치는 성능 측정에 쓰지 않음). 성능을 잴 때만 `QA_WINDOW=1`로 창 실행. 화면 점검은 `tools/smoke.sh --app <사본> --out <폴더>`, UI 캡처는 `--preview`(022). 봇 분석은 `python3 docs/qa/tools/botreport.py <Player.log>...`
- 지하 세계(M1u) 자동 실행
  - 저장 왕복: `-ugSaveTest -savePath <QA 파일>` → `[UgSave] RESULT PASS|FAIL`
  - 화면 점검: `-ugSmoke -ugSmokeOut <폴더> -savePath <QA 파일>`, 이어서 같은 폴더·같은 저장으로 `-ugSmokeStage 2` → `[UgSmoke] RESULT`. 예외·120초 초과 시 FAIL로 끝남
  - 봇: `-ugAutoplay -ugSpeed 4 -ugLimit 2700 -ugSeed <시드> -noSave [-ugShots <폴더>]` → `[UgAuto]` 줄(`timeline`, `split`, `trip`, `wall found/passed`, `area entered`, `summary`, `frames`, `stuck`, `end seed=… reason=…`)
  - 봇 없는 프레임: `-frameProbe -frameProbeMine -savePath <QA 파일>` → `[FrameProbe] summary`·`spike`. 스스로 끝나지 않으므로 제한 시간으로 종료
  - 구 형식 저장: 판 1 봉투를 QA 파일로 두고 실행 → `[UgApp] new game (old save ignored)`
- M0(회귀용, `-m0` 인자): `-m0Smoke -m0SmokeOut <폴더>`, `-m0Autoplay ...`
- 결과 폴더: `docs/qa/results/build/<라벨>/`
- 저장: Mac 빌드 기본은 `~/Library/Application Support/com.ggame.game/save.json`(사용자 사본과 공유, 에디터는 `g-game/g-game`). 빌드 자동 실행은 `-ugAutoplay`/`-ugSaveTest`/`-ugSmoke`만 주면 저장 안 함. 확실히 하려면 `-noSave` 또는 `-savePath <QA 파일>`. 저장을 검증할 때는 `-savePath "$PWD/docs/qa/results/save/<라벨>.json"`. PlayMode 테스트는 부트 전에 `SaveStore.FilePath` 또는 `SaveStore.EnabledOverride = false`
- 주의: 설정(PlayerPrefs)은 에디터·빌드·사용자 사본이 `unity.g-game.g-game`을 함께 씀. 설정을 바꾸는 테스트는 원래 값으로 되돌림

## 테스트 목록
`docs/qa/test-plan-m1u.md`(현재), `docs/qa/test-plan-m0.md` 참고. `test-plan-m1.md`는 폐기. 회차별 결과는 `docs/qa/reports/`.
