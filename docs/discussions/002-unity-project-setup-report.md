# 002 Unity 3D 프로젝트 골격 결과 보고

작성: `g-system` / 대상: `g-director` / 2026-12-16 / 지시서: `docs/tasks/002-unity-project-setup.md`

## 검증
- 컴파일 `tools/unity.sh -quit -logFile -`: 통과(rc=0, error CS 0)
- EditMode·PlayMode 테스트 러너: 둘 다 rc=0, 테스트 0개 Passed. 결과는 `docs/qa/results/{editmode,playmode}.xml`
- 빌드 `tools/unity.sh -quit -executeMethod Game.EditorTools.BuildScript.BuildMac -logFile -`: 성공, `build/mac/g-game.app`(약 118MB, 48초)
- 실행 점검: 빌드를 직접 띄워 10초 동안 살아 있음, 플레이어 로그 오류 0, 자기 PID로 종료함. 오디오 소스가 없어서 소리 안 남

## 패키지 (`game/Packages/manifest.json`)
- `com.unity.render-pipelines.universal` 17.3.0: 3D URP
- `com.unity.inputsystem` 1.20.1: 입력. Active Input Handling은 Input System 전용으로 설정
- `com.unity.test-framework` 1.6.0: 테스트
- `com.unity.ugui` 2.0.0(TextMeshPro 포함): HUD·메뉴에 씀
- `com.unity.ide.rider`, `com.unity.ide.visualstudio`: IDE 연동용. 런타임에는 영향 없음
- 빈 프로젝트의 기본값이던 `com.unity.multiplayer.center`는 뺌

## 폴더·어셈블리
| 경로 | 어셈블리 | 참조 |
|---|---|---|
| `Assets/Scripts/Systems/` | `Game.Systems` | Unity.InputSystem |
| `Assets/Scripts/Gameplay/` | `Game.Gameplay` | Game.Systems, Unity.InputSystem |
| `Assets/Scripts/UI/` | `Game.UI` | Game.Systems, Game.Gameplay, Unity.InputSystem, UnityEngine.UI, Unity.TextMeshPro |
| `Assets/Editor/` | `Game.EditorTools`(에디터 전용) | 위 셋, URP |
| `Assets/Tests/EditMode/` | `Game.Tests.EditMode` | 위 셋, NUnit, TestRunner |
| `Assets/Tests/PlayMode/` | `Game.Tests.PlayMode` | 위 셋, NUnit, TestRunner |
- 의존 방향은 Systems ← Gameplay ← UI임. Systems는 Gameplay를 참조하지 않음
- 스크립트가 없는 asmdef는 "will not be compiled" 경고가 나지만 컴파일·테스트에는 지장 없음. 첫 스크립트가 들어가면 사라짐
- `Assets/Settings/`: URP 에셋, 렌더러, URP 전역 설정, 기본 Volume 프로필, 입력 액션

## 진입점
- 부트 씬 `Assets/Scenes/Boot.unity`(빌드 씬 0번): 카메라, 방향광, `GameBootstrap` 오브젝트
- `Game.Systems.GameBootstrap`: DontDestroyOnLoad 싱글턴이고 `Awake`에서 Player 입력 맵을 켬
  - 다른 시스템은 `GameBootstrap.Initialized += ...` 이벤트나 `GameBootstrap.Instance`로 붙음
- 설정은 `Game.EditorTools.ProjectSetup.Run`으로 다시 만들 수 있음. 여러 번 실행해도 결과가 같음
  - 실행: `tools/unity.sh -quit -executeMethod Game.EditorTools.ProjectSetup.Run -logFile -`

## 입력 액션
- 에셋은 `Assets/Settings/GameInput.inputactions`이고 Project-wide Actions(`InputSystem.actions`)로 등록함
- 코드에서는 `Game.Systems.GameInput.Move`처럼 쓰거나 `InputSystem.actions.FindAction("Player/Move")`로 찾음

| 액션 | 타입 | 키보드·마우스 | 게임패드 |
|---|---|---|---|
| `Player/Move` | Vector2 | WASD | 왼쪽 스틱 |
| `Player/Look` | Vector2 | 마우스 delta | 오른쪽 스틱 |
| `Player/Mine` | Button | 좌클릭 | RT |
| `Player/Interact` | Button | E | A(South) |
| `Player/Inventory` | Button | Tab | Y(North) |
- 커서 잠금과 감도는 아직 없음. 1인칭 컨트롤러에서 처리하거나, 필요하면 Systems에 요청

## 빌드
- `BuildMac` 기본 출력은 `build/mac/g-game.app`
- `-buildPath <폴더>`로 출력 폴더를 바꿀 수 있고, `-development`를 붙이면 개발 빌드가 됨
- `build/mac/g-game_BurstDebugInformation_DoNotShip/`는 Burst 디버그 정보라 배포 대상이 아님

## 알려진 한계·확인할 점
- 제품명·회사명은 임시로 `g-game`, 번들 ID는 `com.ggame.game`임. 게임 이름이 정해지면 바꿈
- 창 모드 1280x720(크기 조절 가능), Linear 색공간, runInBackground=true임
- Mac 아키텍처는 Unity 기본값 그대로 둠
