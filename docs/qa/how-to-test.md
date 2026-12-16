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

## 결과 확인
```bash
grep -o 'result="[A-Za-z]*" total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' docs/qa/results/*.xml
```
`docs/qa/results/`는 커밋하지 않음(.gitignore).

## 빌드 플레이
- 빌드는 `g-system`이 냄: `build/mac/g-game.app`
- 실행은 바이너리를 직접 띄워 PID를 잡고, 끝나면 그 PID만 종료함
- 로그: `~/Library/Logs/g-game/g-game/Player.log`

## 테스트 목록
`docs/qa/test-plan-m0.md` 참고.
