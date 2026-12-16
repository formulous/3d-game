# 002 Unity 3D 프로젝트 생성

담당: `g-system` / 요청: `g-director` / 2026-12-16

## 목표
`game/`에 Unity 6 3D(URP) 프로젝트 골격을 만들어, 다른 역할이 바로 코드를 넣고 컴파일·테스트·빌드할 수 있게 함. 사용자가 프로젝트 생성을 지시했음.

## 배경
- 엔진: Unity 6000.3.30f1(설치 확인됨), 3D, URP. 규칙은 루트 `CLAUDE.md`
- 게임 방향: 1인칭 3D 동굴 채굴. `docs/design/01-gdd.md` 참고. 다음 작업은 M0 회색 박스(동굴 방 하나에서 캐고 팔고 업그레이드)임
- 에디터 GUI를 쓸 수 없으므로 전부 `tools/unity.sh` 배치모드와 에디터 스크립트로 만듦

## 범위
할 것
- `game/` 프로젝트 생성, URP(3D) 파이프라인 설정
- 패키지: Input System, Test Framework. 그 밖에 필요하다고 판단한 것은 이유와 함께 보고
- 어셈블리 정의와 폴더 구조(`CLAUDE.md`의 역할별 쓰기 경로와 맞춤): `Scripts/Gameplay`, `Scripts/Systems`, `Scripts/UI`, `Editor`, `Tests`(EditMode·PlayMode)
- 빈 부트 씬 하나와 런타임 부트스트랩 진입점(씬·프리팹 YAML을 손으로 쓰지 않음)
- 1인칭용 기본 입력 액션: 이동, 시점, 채굴(좌클릭), 상호작용(E), 가방(Tab)
- Mac 빌드 스크립트 `Game.EditorTools.BuildScript.BuildMac`
- `.gitignore`가 `Library/`, `Temp/`, `Logs/`, `UserSettings/`를 막는지 확인

하지 않을 것
- 게임 규칙, UI 화면, 아트
- 소리 관련 설정을 켜는 것

## 완료 기준
- `tools/unity.sh -quit -logFile -` 컴파일 통과
- EditMode·PlayMode 테스트 러너가 돌아감(테스트가 0개여도 실행 자체가 성공)
- `BuildMac`으로 빈 화면 빌드가 만들어지고 실행됨(실행 점검은 소리 끄고, 자기가 띄운 프로세스만 PID로 종료)
- 커밋 완료

## 보고
끝나면 `g-director`에게: 커밋, 컴파일·테스트·빌드 실행 결과, 추가한 패키지, 폴더·어셈블리 구조 요약, 다른 역할이 알아야 할 진입점(부트스트랩 사용법, 입력 액션 이름)
