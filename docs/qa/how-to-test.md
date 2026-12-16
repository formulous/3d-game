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
- 자동 흐름: `-m0Smoke -m0SmokeOut <폴더>`(로그 `[M0Smoke]`), 봇: `-m0Autoplay -m0Speed 1 [-m0Stress] -m0Shots <폴더> -m0Limit <초>`(로그 `[M0Auto]`)
- 결과 폴더: `docs/qa/results/build/<라벨>/`
- 저장(M1~): 기본 `~/Library/Application Support/g-game/g-game/save.json`은 사용자 사본·에디터와 공유함. 빌드 자동 실행은 `-m1Autoplay`/`-m1Smoke`만 주면 저장 안 함. 저장을 검증할 때는 `-savePath "$PWD/docs/qa/results/save/<라벨>.json"`. PlayMode 테스트는 부트 전에 `SaveStore.FilePath` 또는 `SaveStore.EnabledOverride = false`
- 주의: 설정(PlayerPrefs)은 에디터·빌드·사용자 사본이 `unity.g-game.g-game`을 함께 씀. 설정을 바꾸는 테스트는 원래 값으로 되돌림

## 테스트 목록
`docs/qa/test-plan-m0.md`, `docs/qa/test-plan-m1.md` 참고. 회차별 결과는 `docs/qa/reports/`.
