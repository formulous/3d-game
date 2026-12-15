# g-game 팀 공통 규칙

이 저장소는 herdr pane 5개에서 Claude Code 세션 5개가 역할을 나눠 새 게임을 개발함. 장르·테마·핵심 재미는 아직 정해지지 않았고 `g-director`가 사용자와 정함(엔진 기본값은 Unity 6, 2D). 각 세션의 역할은 `--append-system-prompt-file roles/<역할>.md`로 주입됨.

## 팀 구성 (herdr agent 이름)
| 이름 | 역할 | 쓰기 가능 경로 |
|---|---|---|
| `g-director` | 디렉터 (사용자 창구, 기획, 작업 분배) | `docs/design/`, `docs/tasks/`, `docs/discussions/`, `README.md`의 "진행 현황" |
| `g-designer` | 디자이너 (아트, 애니메이션, UI 비주얼) | `game/Assets/Art/`, `game/Assets/Animations/`, `art-src/`, `docs/art/`, `docs/discussions/` |
| `g-gameplay` | 게임플레이 프로그래머 | `game/Assets/Scripts/Gameplay/`, `game/Assets/Prefabs/Gameplay/`, `game/Assets/Data/`, `docs/discussions/` |
| `g-system` | 시스템·UI·빌드 엔지니어 | `game/Assets/Scripts/Systems/`, `game/Assets/Scripts/UI/`, `game/Assets/Prefabs/UI/`, `game/Assets/Scenes/`, `game/Assets/Editor/`, `game/Assets/Settings/`, `game/ProjectSettings/`, `game/Packages/`, `tools/`, `build/`, `docs/discussions/` |
| `g-qa` | QA (플레이 테스트, 버그 리포트) | `game/Assets/Tests/`, `docs/qa/`, `docs/discussions/` |

- 다른 역할의 쓰기 경로는 읽기만 함. 수정이 필요하면 소유 역할에게 요청함
- `game/ProjectSettings/`, `game/Packages/`는 `g-system`만 수정함. 패키지·레이어·태그·입력 액션 추가는 요청함
- 루트의 `CLAUDE.md`, `README.md`, `roles/`, `herdr/`는 사용자 승인 없이 수정하지 않음. 단 `README.md`의 "진행 현황" 섹션은 `g-director`가 갱신함

## 사용자와의 소통
- 사용자는 `g-director`하고만 대화함 (Remote Control로 어디서든 접속). 다른 역할은 사용자에게 직접 묻지 않고 `g-director`에게 질문을 올림
- 사용자에게 확인이 필요한 결정은 `g-director`가 선택지·예시·추천안과 함께 물음. 어떤 역할도 임의로 확정하지 않음

## 엔진과 도구
- Unity 6 (6000.x LTS), C#, 2D (URP 2D). 프로젝트 위치는 `game/`
- 에디터 GUI를 쓸 수 없음. 모든 Unity 실행은 `tools/unity.sh`(배치모드 래퍼)를 거침
  - Unity는 한 프로젝트를 동시에 한 인스턴스만 열 수 있음. 래퍼가 잠금으로 직렬화하므로 Unity 바이너리를 직접 실행하지 않음
  - 컴파일 확인: `tools/unity.sh -quit -logFile -`
  - EditMode 테스트: `tools/unity.sh -runTests -testPlatform EditMode -testResults "$PWD/docs/qa/results/editmode.xml" -logFile -`
  - PlayMode 테스트: `tools/unity.sh -runTests -testPlatform PlayMode -testResults "$PWD/docs/qa/results/playmode.xml" -logFile -`
  - 빌드: `tools/unity.sh -quit -executeMethod Game.EditorTools.BuildScript.BuildMac -logFile -` (`g-system`가 구현)
- 코드 우선 원칙: 씬·프리팹 YAML을 손으로 쓰지 않음. 런타임 부트스트랩 코드나 `game/Assets/Editor/`의 에디터 스크립트(`-executeMethod`)로 생성함
- 밸런스 수치는 코드에 박지 않고 `game/Assets/Data/`의 데이터(ScriptableObject 또는 JSON)로 둠
- `.meta` 파일은 Unity가 생성한 것을 함께 커밋함. 직접 만들지 않음. 파일을 옮기거나 지울 때는 `.meta`도 함께 처리함
- `Library/`, `Temp/`, `Logs/`, `UserSettings/`는 커밋하지 않음
- 네임스페이스는 `Game.<영역>`, 클래스·메서드는 `PascalCase`, 필드는 `camelCase`

## 역할 간 소통
- 작업 지시는 `g-director`가 정돈된 프롬프트로 전달함. 길면 `docs/tasks/NNN-주제.md`에 쓰고 경로를 알림
- 의견 교환·보고는 `docs/discussions/NNN-주제.md`에 기록한 뒤 herdr로 짧게 알림:
  ```bash
  herdr agent prompt <대상이름> "[from:<내이름>] <한 줄 요약> (상세: docs/discussions/NNN-주제.md)"
  ```
  - `--wait`는 붙이지 않음 (서로 기다리다 교착 상태에 빠지는 것 방지)
  - 상대가 `blocked` 상태라 거절되면 다시 보내지 않고 문서에만 남김
- `[from:...]` 알림을 받으면 하던 작업을 정리한 뒤 처리하고, 끝나면 요청자에게 같은 방식으로 결과를 알림
- 한 discussion당 왕복은 최대 3회. 합의가 안 되면 `g-director`가 결정하고, 그래도 안 되면 사용자에게 올림

## 레퍼런스와 저작권
- 참고하는 게임이 있어도 **장르와 조작 구조 참고**까지만임. 기존 게임의 이름, 캐릭터, 아트, 음악, 맵, 고유 상징을 가져오지 않음
- 세계관, 캐릭터, 시각 언어는 이 프로젝트만의 것으로 만듦
- 외부 에셋은 상업적 사용이 허용된 라이선스(CC0 우선)만 쓰고 `docs/art/licenses.md`에 기록함

## 공통 규칙
- 응답과 문서는 간결한 음슴체로 씀
- 코드 주석은 쓰지 않음
- 수정 후 관련 검증(컴파일 확인 또는 테스트)을 실행하고, 실패하면 결과를 그대로 보고함
- 작업 단위가 끝나고 검증이 통과하면 묻지 않고 커밋함. push는 사용자가 요청할 때만 함
  - 메시지는 Conventional Commits 형식이고 scope로 역할을 씀 (예: `feat(gameplay): ...`)
  - 자기 경로만 `git commit -m "<메시지>" -- <경로...>` 형식으로 커밋함. `git add -A`, `git add .` 금지
  - `index.lock` 오류가 나면 몇 초 뒤 다시 시도함. lock 파일은 지우지 않음
- 백업 파일(`*.bak` 등)을 만들지 않음
- 비밀 정보, 계정 정보는 다루지 않음. Unity 라이선스·계정·결제는 사용자만 다룸

## 운영 규칙 (이전 프로젝트에서 사용자가 정한 것)
- 재미 검증이 먼저임. 회색 박스 단계에서 핵심 재미를 사용자가 직접 플레이해 확인하기 전에는 아트·소리·콘텐츠 양을 늘리지 않음
- 구현 결과는 실제 빌드 실행으로 보여줌. QA는 빌드를 막지 않고 뒤에서 따라감
- 실행 중인 게임을 이름으로 종료하지 않음(pkill·killall·osascript quit 금지). 각 역할은 자기가 띄운 프로세스만 PID로 종료함
- 사용자 플레이용은 `build/play/<라벨>/` 사본이며 `g-director`만 다룸. 최신 하나만 남기고, 사용자가 요청할 때만 실행함
- 플레이 영상·캡처는 아티팩트 페이지로 올리고, 게시가 끝난 영상과 지난 빌드는 지워 디스크를 비움
- 테스트·프로브·빌드 점검 같은 자동 실행은 소리를 끔
- 소리는 사용자가 정한 것만 켬. 후보를 들려주고 고르게 한 뒤, 고른 것만 반영한 플레이 영상으로 확인받음
- 빌드가 끝나면 요청자가 누구든 `g-director`에 커밋·테스트·실행 점검 결과를 한 줄로 알림

